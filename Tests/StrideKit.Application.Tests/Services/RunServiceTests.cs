using Moq;
using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Application.Exceptions;
using StrideKit.Application.Implementations.Services;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;
using System.Text.Json;
using Xunit;

namespace StrideKit.Application.Tests.Services
{
    public class RunServiceTests
    {
        private const string Owner = "runner";
        private const int Id = 17;
        private static readonly DateTimeOffset Start = new(2025, 1, 12, 7, 0, 0, TimeSpan.FromHours(-6));
        private static CancellationToken Token => TestContext.Current.CancellationToken;
        private readonly Mock<IRunRepository> _runs = new(MockBehavior.Strict);
        private readonly Mock<IShoeRepository> _shoes = new(MockBehavior.Strict);
        private readonly Mock<ICurrentUserService> _current = new();
        private readonly RunService _service;

        public RunServiceTests()
        {
            _current.SetupGet(c => c.UserId).Returns(Owner);
            _service = new RunService(_runs.Object, _shoes.Object, _current.Object);
        }

        private static Shoe Pair(int id) => new("Brand", "Model", 10, Owner) { Id = id };

        private static Run Existing() => Run.CreateManual(Owner,
            new RunDetails("Original", ActivityType.Easy, Start, 1000, 300), Pair(4));

        private static CreateRunRequest Create(int? shoeId = null, double meters = 5000) => new()
        {
            Title = "  Trail race  ", ActivityType = ActivityType.Race, StartTime = Start,
            DistanceMeters = meters, DurationSeconds = 1500, ShoeId = shoeId, RaceDistance = RaceDistance.FiveK,
            SurfaceType = SurfaceType.Trail, AverageHeartRate = 150, MaxHeartRate = 175,
            AverageCadence = 172, ElapsedSeconds = 1550, ElevationGainMeters = 42.5,
            Calories = 320, PerceivedEffort = 7, Notes = "  Good finish  "
        };

        private static UpdateRunRequest Edit(int? shoeId, DateTimeOffset? start = null) => new()
        {
            Title = "Edited", ActivityType = ActivityType.Tempo, StartTime = start ?? Start,
            DistanceMeters = 3000, DurationSeconds = 750, ShoeId = shoeId
        };

        [Fact]
        public async Task CreateRunAsync_UsesCurrentOwnerAndMapsManualRunWithoutShoe()
        {
            _runs.Setup(r => r.AddAsync(It.IsAny<Run>(), Token)).Returns(Task.CompletedTask);

            var result = await _service.CreateRunAsync(Create(), Token);

            _runs.Verify(r => r.AddAsync(It.Is<Run>(run => run.UserId == Owner &&
                run.Source == RunSource.Manual && run.ExternalActivityId == null), Token), Times.Once);
            _runs.VerifyNoOtherCalls();
            _shoes.VerifyNoOtherCalls();
            Assert.Null(result.ShoeId);
            Assert.Equal(RunSource.Manual, result.Source);
            Assert.Equal("Trail race", result.Title);
            Assert.Equal(ActivityType.Race, result.ActivityType);
            Assert.True(Start.EqualsExact(result.StartTime));
            Assert.Equal(RaceDistance.FiveK, result.RaceDistance);
            Assert.Equal(SurfaceType.Trail, result.SurfaceType);
            Assert.Equal(1550, result.ElapsedSeconds);
            Assert.Equal(150, result.AverageHeartRate);
            Assert.Equal(175, result.MaxHeartRate);
            Assert.Equal(172, result.AverageCadence);
            Assert.Equal(42.5, result.ElevationGainMeters);
            Assert.Equal(320, result.Calories);
            Assert.Equal(7, result.PerceivedEffort);
            Assert.Equal("Good finish", result.Notes);
            Assert.Equal(300, result.AveragePaceSecondsPerKilometer);
            Assert.Equal(482.8032, result.AveragePaceSecondsPerMile, 8);
            Assert.Equal(5000d / 1500, result.AverageSpeedMetersPerSecond);
        }

        [Fact]
        public async Task CreateRunAsync_AllowsBackdatedActivityWithOwnedArchivedShoe()
        {
            var shoe = Pair(42);
            shoe.Retire();
            shoe.Archive();
            _shoes.Setup(s => s.GetByIdAsync(42, Owner, Token)).ReturnsAsync(shoe);
            _runs.Setup(r => r.AddAsync(It.IsAny<Run>(), Token)).Returns(Task.CompletedTask);

            var result = await _service.CreateRunAsync(Create(42), Token);

            Assert.Equal(42, result.ShoeId);
            _runs.Verify(r => r.AddAsync(It.Is<Run>(a => a.ShoeId == 42), Token), Times.Once);
            _shoes.Verify(s => s.GetByIdAsync(42, Owner, Token), Times.Once);
            _shoes.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task MissingOwner_RejectsAllOperationsBeforeRepositoryAccess()
        {
            _current.SetupGet(c => c.UserId).Returns(" ");
            await Assert.ThrowsAsync<MissingRunOwnerException>(() => _service.GetAllRunsAsync(new RunQuery(), Token));
            await Assert.ThrowsAsync<MissingRunOwnerException>(() => _service.GetRunByIdAsync(Id, Token));
            await Assert.ThrowsAsync<MissingRunOwnerException>(() => _service.CreateRunAsync(Create(42), Token));
            await Assert.ThrowsAsync<MissingRunOwnerException>(() => _service.UpdateRunAsync(Id, Edit(42), Token));
            await Assert.ThrowsAsync<MissingRunOwnerException>(() => _service.DeleteRunAsync(Id, Token));
            _runs.VerifyNoOtherCalls();
            _shoes.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        public async Task InvalidIdentifiers_AreRejectedBeforeLookup(int id)
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetRunByIdAsync(id, Token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.UpdateRunAsync(id, Edit(null), Token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.DeleteRunAsync(id, Token));
            await Assert.ThrowsAsync<DomainValidationException>(() => _service.CreateRunAsync(Create(id), Token));
            await Assert.ThrowsAsync<DomainValidationException>(() => _service.UpdateRunAsync(Id, Edit(id), Token));
            await Assert.ThrowsAsync<DomainValidationException>(() => _service.CreateRunAsync(Create(42, 0), Token));
            _runs.VerifyNoOtherCalls();
            _shoes.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetRunByIdAsync_ReadsOnlyOwnedRun()
        {
            _runs.Setup(r => r.GetByIdAsync(Id, Owner, Token)).ReturnsAsync(Existing());
            var result = await _service.GetRunByIdAsync(Id, Token);
            Assert.Equal("Original", result.Title);
            Assert.Equal(4, result.ShoeId);
            _runs.Verify(r => r.GetByIdAsync(Id, Owner, Token), Times.Once);
            _runs.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task UnknownOrForeignRun_IsNotFoundBeforeShoeLookup()
        {
            _runs.Setup(r => r.GetByIdAsync(Id, Owner, Token)).ReturnsAsync((Run?)null);
            _runs.Setup(r => r.GetForUpdateAsync(Id, Owner, Token)).ReturnsAsync((Run?)null);
            var read = await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetRunByIdAsync(Id, Token));
            var edit = await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateRunAsync(Id, Edit(42), Token));
            Assert.Equal(read.Message, edit.Message);
            _shoes.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task MissingOrForeignShoe_ReturnsSameErrorWithoutWriting(bool foreign)
        {
            var run = Existing();
            var shoe = foreign ? new Shoe("Other", "Pair", 0, "other") { Id = 42 } : null;
            _runs.Setup(r => r.GetForUpdateAsync(Id, Owner, Token)).ReturnsAsync(run);
            _shoes.Setup(s => s.GetByIdAsync(42, Owner, Token)).ReturnsAsync(shoe);

            var create = await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.CreateRunAsync(Create(42), Token));
            var edit = await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateRunAsync(Id, Edit(42), Token));

            Assert.Equal("Shoe was not found.", create.Message);
            Assert.Equal(create.Message, edit.Message);
            Assert.Equal("Original", run.Title);
            Assert.Equal(4, run.ShoeId);
            _runs.Verify(r => r.GetForUpdateAsync(Id, Owner, Token), Times.Once);
            _runs.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(null)]
        [InlineData(42)]
        public async Task UpdateRunAsync_ReplacesOrClearsShoeAndSavesOnce(int? shoeId)
        {
            var run = Existing();
            _runs.Setup(r => r.GetForUpdateAsync(Id, Owner, Token)).ReturnsAsync(run);
            if (shoeId.HasValue)
                _shoes.Setup(s => s.GetByIdAsync(42, Owner, Token)).ReturnsAsync(Pair(42));
            _runs.Setup(r => r.SaveChangesAsync(Token)).Returns(Task.CompletedTask);

            var result = await _service.UpdateRunAsync(Id, Edit(shoeId), Token);

            Assert.Equal(shoeId, run.ShoeId);
            Assert.Equal(shoeId, result.ShoeId);
            Assert.Equal(Owner, run.UserId);
            Assert.Equal("Edited", result.Title);
            Assert.Equal(250, result.AveragePaceSecondsPerKilometer);
            _runs.Verify(r => r.SaveChangesAsync(Token), Times.Once);
            _current.VerifyGet(c => c.UserId, Times.Once);
        }

        [Fact]
        public async Task UpdateRunAsync_RejectsIneligibleArchivedShoeWithoutSaving()
        {
            var shoe = Pair(42);
            shoe.Archive();
            var run = Existing();
            _runs.Setup(r => r.GetForUpdateAsync(Id, Owner, Token)).ReturnsAsync(run);
            _shoes.Setup(s => s.GetByIdAsync(42, Owner, Token)).ReturnsAsync(shoe);
            var request = Edit(42, shoe.DateArchived!.Value.AddSeconds(1));
            await Assert.ThrowsAsync<ShoeHistoryConflictException>(() => _service.UpdateRunAsync(Id, request, Token));
            Assert.Equal("Original", run.Title);
            Assert.Equal(4, run.ShoeId);
            _runs.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(0)]
        public async Task DeleteRunAsync_UsesAffectedCountWithoutAdditionalReadsOrWrites(int affected)
        {
            _runs.Setup(r => r.DeleteAsync(Id, Owner, Token)).ReturnsAsync(affected);
            if (affected == 0)
                await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.DeleteRunAsync(Id, Token));
            else
                await _service.DeleteRunAsync(Id, Token);
            _runs.Verify(r => r.DeleteAsync(Id, Owner, Token), Times.Once);
            _runs.VerifyNoOtherCalls();
            _shoes.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public async Task GetAllRunsAsync_PassesFiltersAndUsesWholeResultForRates(int page)
        {
            var query = new RunQuery
            {
                Page = page, PageSize = 1, ActivityType = ActivityType.Easy,
                ShoeId = 4, From = Start, To = Start.AddDays(1)
            };
            var rows = new RunPage(page == 1 ? [Existing()] : [], 2, 4000, 1320);
            _runs.Setup(r => r.GetPageAsync(Owner, query, Token)).ReturnsAsync(rows);

            var result = await _service.GetAllRunsAsync(query, Token);

            Assert.Equal(page, result.Page);
            Assert.Equal(1, result.PageSize);
            Assert.Equal(2, result.Summary.Count);
            Assert.Equal(4000, result.Summary.TotalDistanceMeters);
            Assert.Equal(1320, result.Summary.TotalDurationSeconds);
            Assert.Equal(330, result.Summary.AveragePaceSecondsPerKilometer);
            Assert.Equal(4000d / 1320, result.Summary.AverageSpeedMetersPerSecond);
            if (page == 1)
                Assert.Equal(300, Assert.Single(result.Items).AveragePaceSecondsPerKilometer);
            else
                Assert.Empty(result.Items);
            _runs.Verify(r => r.GetPageAsync(Owner, query, Token), Times.Once);
            _runs.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetAllRunsAsync_NoMatchesReturnsNullRatesAndDefaultPaging()
        {
            var query = new RunQuery();
            _runs.Setup(r => r.GetPageAsync(Owner, query, Token)).ReturnsAsync(new RunPage([], 0, 0, 0));
            var result = await _service.GetAllRunsAsync(query, Token);
            Assert.Equal(1, result.Page);
            Assert.Equal(25, result.PageSize);
            Assert.Empty(result.Items);
            Assert.Equal(0, result.Summary.Count);
            Assert.Null(result.Summary.AveragePaceSecondsPerKilometer);
            Assert.Null(result.Summary.AveragePaceSecondsPerMile);
            Assert.Null(result.Summary.AverageSpeedMetersPerSecond);
        }

        [Fact]
        public async Task GetAllRunsAsync_InvalidFiltersAreRejectedBeforeQuery()
        {
            RunQuery[] invalid =
            [
                new() { ActivityType = (ActivityType)0 }, new() { ShoeId = 0 },
                new() { From = Start, To = Start }, new() { From = Start, To = Start.AddDays(-1) },
                new() { Page = 0 }, new() { PageSize = 0 }, new() { PageSize = 101 },
                new() { Page = int.MaxValue, PageSize = 100 }
            ];
            foreach (var query in invalid)
                await Assert.ThrowsAsync<DomainValidationException>(() => _service.GetAllRunsAsync(query, Token));
            _runs.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetRunByIdAsync_PropagatesCancellation()
        {
            using var source = new CancellationTokenSource();
            source.Cancel();
            _runs.Setup(r => r.GetByIdAsync(Id, Owner, source.Token)).Returns(Task.FromCanceled<Run?>(source.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.GetRunByIdAsync(Id, source.Token));
        }

        [Fact]
        public void Requests_RequireExplicitShoeOnUpdateAndRejectServerFields()
        {
            var json = """{"title":"Run","activityType":1,"startTime":"2025-01-01T00:00:00Z","distanceMeters":1,"durationSeconds":1}""";
            Assert.Null(JsonSerializer.Deserialize<CreateRunRequest>(json, JsonSerializerOptions.Web)!.ShoeId);
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdateRunRequest>(json, JsonSerializerOptions.Web));
            var update = json[..^1] + ""","shoeId":null}""";
            Assert.Null(JsonSerializer.Deserialize<UpdateRunRequest>(update, JsonSerializerOptions.Web)!.ShoeId);
            foreach (var field in new[] { "userId", "source", "externalActivityId", "dateAdded" })
            {
                var payload = update[..^1] + ",\"" + field + "\":null}";
                Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CreateRunRequest>(payload, JsonSerializerOptions.Web));
                Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdateRunRequest>(payload, JsonSerializerOptions.Web));
            }
        }
    }
}
