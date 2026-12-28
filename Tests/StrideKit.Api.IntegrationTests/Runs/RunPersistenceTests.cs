using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using StrideKit.Api.IntegrationTests.Fixtures;
using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Infrastructure.Identity.Entities;
using StrideKit.Infrastructure.Persistence;
using StrideKit.Infrastructure.Repositories;
using Xunit;

namespace StrideKit.Api.IntegrationTests.Runs;

public sealed class RunPersistenceTests(StrideKitApiFactory factory)
    : IClassFixture<StrideKitApiFactory>, IAsyncLifetime
{
    private const string Owner = "first";
    private const string Other = "second";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 7, 0, 0, TimeSpan.FromHours(-6));
    private readonly Shoe _pair = new("Brand", "First", 10, Owner);
    private readonly Shoe _otherPair = new("Brand", "Second", 5, Other);
    private IServiceScope _scope = null!;
    private StrideKitDbContext _db = null!;
    private RunRepository _runs = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _scope = factory.Services.CreateScope();
        _db = factory.VerifiedContext(_scope);
        _runs = new RunRepository(_db);
        _db.Users.AddRange(new ApplicationUser { Id = Owner }, new ApplicationUser { Id = Other });
        _db.Shoes.AddRange(_pair, _otherPair);
        await _db.SaveChangesAsync(Token);
        _db.ChangeTracker.Clear();
    }

    public ValueTask DisposeAsync()
    {
        _scope?.Dispose();
        return ValueTask.CompletedTask;
    }

    private static RunDetails Details(double meters = 1000, int seconds = 300, DateTimeOffset? start = null,
        ActivityType type = ActivityType.Easy) => new("Run", type, start ?? Start, meters, seconds);

    [Fact]
    public async Task ReadAndDelete_RequireOwnerAndLeaveShoeAndUserIntact()
    {
        var run = Run.CreateManual(Owner, Details(), _pair);
        await _runs.AddAsync(run, Token);
        Assert.True(run.Id > 0);
        _db.ChangeTracker.Clear();
        Assert.Null(await _runs.GetByIdAsync(run.Id, Other, Token));
        Assert.Null(await _runs.GetForUpdateAsync(run.Id, Other, Token));
        Assert.Equal(0, await _runs.DeleteAsync(run.Id, Other, Token));
        var saved = await _runs.GetByIdAsync(run.Id, Owner, Token);
        Assert.NotNull(saved);
        Assert.True(Start.EqualsExact(saved.StartTime));
        Assert.Equal(RunSource.Manual, saved.Source);
        Assert.Equal(_pair.Id, saved.ShoeId);
        Assert.Empty(_db.ChangeTracker.Entries());

        Assert.Equal(1, await _runs.DeleteAsync(run.Id, Owner, Token));
        Assert.Equal(0, await _runs.DeleteAsync(run.Id, Owner, Token));
        Assert.Null(await _runs.GetByIdAsync(run.Id, Owner, Token));
        Assert.True(await _db.Users.AnyAsync(user => user.Id == Owner, Token));
        Assert.True(await _db.Shoes.AnyAsync(shoe => shoe.Id == _pair.Id, Token));
    }

    [Fact]
    public async Task Page_FiltersBeforeTotalsAndUsesStableOrderingAcrossEqualInstants()
    {
        var one = Run.CreateManual(Owner, Details(seconds: int.MaxValue), _pair);
        var two = Run.CreateManual(Owner, Details(2000, 600, Start.ToUniversalTime()), _pair);
        await _runs.AddAsync(one, Token);
        await _runs.AddAsync(two, Token);
        _db.Runs.AddRange(
            Run.CreateManual(Owner, Details(start: Start.AddTicks(-1)), _pair),
            Run.CreateManual(Owner, Details(start: Start.AddDays(1)), _pair),
            Run.CreateManual(Owner, Details(type: ActivityType.Tempo), _pair),
            Run.CreateManual(Owner, Details()),
            Run.CreateManual(Other, Details(), _otherPair));
        await _db.SaveChangesAsync(Token);
        _db.ChangeTracker.Clear();

        for (int page = 1; page <= 3; page++)
        {
            var query = new RunQuery
            {
                From = Start, To = Start.AddDays(1), ShoeId = _pair.Id,
                ActivityType = ActivityType.Easy, Page = page, PageSize = 1
            };
            var result = await _runs.GetPageAsync(Owner, query, Token);
            Assert.Equal(2, result.Count);
            Assert.Equal(3000, result.TotalDistanceMeters);
            Assert.Equal(int.MaxValue + 600L, result.TotalDurationSeconds);
            if (page == 3)
                Assert.Empty(result.Items);
            else
                Assert.Equal(page == 1 ? two.Id : one.Id, Assert.Single(result.Items).Id);
        }

        var all = await _runs.GetPageAsync(Owner, new RunQuery(), Token);
        Assert.Equal(6, all.Count);
        Assert.Equal(Start.AddDays(1), all.Items[0].StartTime);
        var tempo = await _runs.GetPageAsync(Owner, new RunQuery { ActivityType = ActivityType.Tempo }, Token);
        Assert.Equal(ActivityType.Tempo, Assert.Single(tempo.Items).ActivityType);
        var empty = await _runs.GetPageAsync(Owner, new RunQuery { ShoeId = _otherPair.Id }, Token);
        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.Count);
        Assert.Equal(0, empty.TotalDistanceMeters);
        Assert.Equal(0, empty.TotalDurationSeconds);
        Assert.Empty(_db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ListQueries_AggregateInSqlWithBoundedCommandCounts()
    {
        // Keep the fixture's connection guard. Capture executed SQL only for this read context.
        var commands = new List<string>();
        var options = _scope.ServiceProvider.GetRequiredService<DbContextOptions<StrideKitDbContext>>();
        await using var reader = new StrideKitDbContext(new DbContextOptionsBuilder<StrideKitDbContext>(options)
            .LogTo(commands.Add, [RelationalEventId.CommandExecuted]).Options);
        factory.Validate(reader.Database.GetDbConnection());
        var shoes = new ShoeRepository(reader);
        var runs = new RunRepository(reader);

        async Task CheckReads(int count)
        {
            commands.Clear();
            var rotation = await shoes.GetAllWithDistanceAsync(Owner, false, Token);
            Assert.Equal(count, rotation.Count);
            Assert.All(rotation, row => Assert.Equal(1000, row.TotalDistanceMeters));
            Assert.Contains("SUM(", Assert.Single(commands));

            commands.Clear();
            var page = await runs.GetPageAsync(Owner, new RunQuery { PageSize = 1 }, Token);
            Assert.Single(page.Items);
            Assert.Equal(count, page.Count);
            Assert.Equal(1000d * count, page.TotalDistanceMeters);
            Assert.Equal(300L * count, page.TotalDurationSeconds);
            Assert.Collection(commands,
                aggregate =>
                {
                    Assert.Contains("COUNT_BIG(", aggregate);
                    Assert.Contains("SUM(", aggregate);
                },
                items =>
                {
                    Assert.Contains("ORDER BY", items);
                    Assert.Contains("OFFSET", items);
                    Assert.Contains("FETCH NEXT", items);
                });
            Assert.Empty(reader.ChangeTracker.Entries());
        }

        await _runs.AddAsync(Run.CreateManual(Owner, Details(), _pair), Token);
        await CheckReads(1);
        var additional = Enumerable.Range(2, 24).Select(i => new Shoe("Brand", $"Pair {i}", 0, Owner)).ToList();
        _db.Shoes.AddRange(additional);
        await _db.SaveChangesAsync(Token);
        _db.Runs.AddRange(additional.Select(shoe => Run.CreateManual(Owner, Details(), shoe)));
        await _db.SaveChangesAsync(Token);
        await CheckReads(25);

        commands.Clear();
        var empty = await runs.GetPageAsync(Owner, new RunQuery { ActivityType = ActivityType.Race }, Token);
        Assert.Empty(empty.Items);
        Assert.Contains("COUNT_BIG(", Assert.Single(commands));
    }

    [Fact]
    public async Task ShoeDistance_TracksEditsReassignmentRemovalAndDeletion()
    {
        var shoes = new ShoeRepository(_db);
        var second = new Shoe("Brand", "Retired", 4, Owner);
        second.Retire();
        second.Archive();
        await shoes.AddAsync(second, Token);

        var run = Run.CreateManual(Owner, Details(1609.344));
        await _runs.AddAsync(run, Token);
        await _runs.AddAsync(Run.CreateManual(Other, Details(), _otherPair), Token);
        _db.ChangeTracker.Clear();

        async Task Check(double firstMiles, double secondMiles)
        {
            var first = Assert.Single(await shoes.GetAllWithDistanceAsync(Owner, false, Token));
            var archived = Assert.Single(await shoes.GetAllWithDistanceAsync(Owner, true, Token));
            Assert.Equal(firstMiles, first.Shoe.CalculateCurrentMileage(first.TotalDistanceMeters), 8);
            Assert.Equal(secondMiles, archived.Shoe.CalculateCurrentMileage(archived.TotalDistanceMeters), 8);
            var detail = await shoes.GetWithDistanceAsync(second.Id, Owner, Token);
            Assert.NotNull(detail);
            Assert.Equal(archived.TotalDistanceMeters, detail.TotalDistanceMeters);
            Assert.Null(await shoes.GetWithDistanceAsync(second.Id, Other, Token));
            Assert.Empty(_db.ChangeTracker.Entries<Shoe>());
        }

        await Check(10, 4);
        var tracked = await _runs.GetForUpdateAsync(run.Id, Owner, Token);
        Assert.NotNull(tracked);
        tracked.ChangeShoe(_pair);
        await _runs.SaveChangesAsync(Token);
        await Check(11, 4);
        tracked.Update(Details(3218.688), _pair);
        await _runs.SaveChangesAsync(Token);
        await Check(12, 4);
        tracked.ChangeShoe(second);
        await _runs.SaveChangesAsync(Token);
        await Check(10, 6);
        tracked.ChangeShoe(null);
        await _runs.SaveChangesAsync(Token);
        await Check(10, 4);
        tracked.ChangeShoe(second);
        await _runs.SaveChangesAsync(Token);
        _db.ChangeTracker.Clear();
        Assert.Equal(1, await _runs.DeleteAsync(run.Id, Owner, Token));
        await Check(10, 4);
        Assert.Equal(0, (await _runs.GetPageAsync(Owner, new RunQuery(), Token)).Count);
    }

    [Fact]
    public async Task ConcurrentDelete_DoesNotResurrectTrackedRun()
    {
        var run = Run.CreateManual(Owner, Details());
        await _runs.AddAsync(run, Token);
        _db.ChangeTracker.Clear();
        var edit = await _runs.GetForUpdateAsync(run.Id, Owner, Token);
        Assert.NotNull(edit);
        using var scope = factory.Services.CreateScope();
        var concurrent = new RunRepository(factory.VerifiedContext(scope));
        Assert.Equal(1, await concurrent.DeleteAsync(run.Id, Owner, Token));

        edit.Update(Details(2000), null);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _runs.SaveChangesAsync(Token));
        Assert.Null(await concurrent.GetByIdAsync(run.Id, Owner, Token));
    }

    [Fact]
    public async Task ForeignKeys_BlockCrossOwnerAssociationAndPrincipalDeletes()
    {
        var run = Run.CreateManual(Owner, Details(), _pair);
        await _runs.AddAsync(run, Token);
        var mismatch = await Assert.ThrowsAsync<SqlException>(() => _db.Runs
            .Where(r => r.Id == run.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ShoeId, _otherPair.Id), Token));
        Assert.Equal(547, mismatch.Number);
        Assert.Contains("FK_Runs_Shoes_UserId_ShoeId", mismatch.Message);
        var deleteShoe = await Assert.ThrowsAsync<SqlException>(() =>
            _db.Shoes.Where(s => s.Id == _pair.Id).ExecuteDeleteAsync(Token));
        Assert.Equal(547, deleteShoe.Number);
        var deleteOwner = await Assert.ThrowsAsync<SqlException>(() =>
            _db.Users.Where(user => user.Id == Owner).ExecuteDeleteAsync(Token));
        Assert.Equal(547, deleteOwner.Number);

        _db.Shoes.Remove(_pair);
        var trackedDelete = await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync(Token));
        Assert.Equal(547, Assert.IsType<SqlException>(trackedDelete.InnerException).Number);
        _db.ChangeTracker.Clear();
        Assert.Equal(_pair.Id, (await _db.Runs.SingleAsync(Token)).ShoeId);
        Assert.True(await _db.Shoes.AnyAsync(s => s.Id == _pair.Id, Token));
    }

    [Fact]
    public async Task ExternalIdentity_IsUniqueWithinOwnerAndProviderAndCaseSensitive()
    {
        async Task Insert(string userId, RunSource source, string externalId)
        {
            var row = Run.CreateManual(userId, Details());
            _db.Runs.Add(row);
            _db.Entry(row).Property(r => r.Source).CurrentValue = source;
            _db.Entry(row).Property(r => r.ExternalActivityId).CurrentValue = externalId;
            await _db.SaveChangesAsync(Token);
        }

        await Insert(Owner, RunSource.Garmin, "001A");
        await Insert(Owner, RunSource.Garmin, "001a");
        await Insert(Other, RunSource.Garmin, "001A");
        await Insert(Owner, RunSource.Strava, "001A");
        var conflict = await Assert.ThrowsAsync<DbUpdateException>(() => Insert(Owner, RunSource.Garmin, "001A"));
        Assert.Equal(2601, Assert.IsType<SqlException>(conflict.InnerException).Number);
        Assert.Equal(4, await _db.Runs.CountAsync(Token));
    }

    [Theory]
    [InlineData("Title", " ", "Title")]
    [InlineData("DistanceMeters", 0d, "Distance")]
    [InlineData("DurationSeconds", 0, "Duration")]
    [InlineData("ElapsedSeconds", 299, "Elapsed")]
    [InlineData("AverageHeartRate", 0, "HeartRate")]
    [InlineData("MaxHeartRate", 0, "HeartRate")]
    [InlineData("AverageCadence", 0, "Cadence")]
    [InlineData("ElevationGainMeters", -1d, "Elevation")]
    [InlineData("Calories", -1, "Calories")]
    [InlineData("PerceivedEffort", 11, "Effort")]
    [InlineData("ActivityType", (ActivityType)99, "ActivityType")]
    [InlineData("SurfaceType", (SurfaceType)99, "SurfaceType")]
    [InlineData("RaceDistance", RaceDistance.FiveK, "RaceDistance")]
    [InlineData("Source", (RunSource)99, "Source")]
    [InlineData("ExternalActivityId", "manual", "Source")]
    public async Task CheckConstraints_RejectInvalidRowsBypassingDomain(string property, object invalid, string constraint)
    {
        var run = Run.CreateManual(Owner, Details());
        _db.Runs.Add(run);
        _db.Entry(run).Property(property).CurrentValue = invalid;
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync(Token));
        var sql = Assert.IsType<SqlException>(failure.InnerException);
        Assert.Equal(547, sql.Number);
        Assert.Contains("CK_Runs_" + constraint, sql.Message);
        Assert.False(await _db.Runs.AnyAsync(Token));
    }
}
