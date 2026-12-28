using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrideKit.Api.IntegrationTests.Fixtures;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Infrastructure.Identity.Entities;
using StrideKit.Infrastructure.Repositories;
using Xunit;

namespace StrideKit.Api.IntegrationTests.Runs;

public class RunMigrationTests
{
    [Fact]
    public async Task AddRuns_PreservesExistingOwnerShoeAndPreferenceJson()
    {
        var token = TestContext.Current.CancellationToken;
        await using var factory = new StrideKitApiFactory();
        var owner = new ApplicationUser { UserName = "ExistingRunner" };
        var shoe = new Shoe("Brand", "Model", 42.5, owner.Id)
        {
            RunTypes = [RunType.TempoRun, RunType.EasyRun]
        };
        string? originalJson = null;
        await factory.VerifyUpgradeAsync(async db =>
        {
            db.Users.Add(owner);
            db.Shoes.Add(shoe);
            await db.SaveChangesAsync(token);
            originalJson = await db.Database.SqlQuery<string>(
                $"SELECT [RunTypes] AS [Value] FROM [Shoes] WHERE [Id] = {shoe.Id}").SingleAsync(token);
        });

        using var scope = factory.Services.CreateScope();
        var context = factory.VerifiedContext(scope);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(token));
        Assert.Equal(owner.Id, (await context.Users.SingleAsync(token)).Id);
        var row = await new ShoeRepository(context).GetWithDistanceAsync(shoe.Id, owner.Id, token);
        Assert.NotNull(row);
        Assert.Equal(42.5, row.Shoe.StartingMileage);
        Assert.Equal(0, row.TotalDistanceMeters);
        Assert.Equal(shoe.RunTypes, row.Shoe.RunTypes);
        Assert.Equal(originalJson, await context.Database.SqlQuery<string>(
            $"SELECT [RunTypes] AS [Value] FROM [Shoes] WHERE [Id] = {shoe.Id}").SingleAsync(token));
    }
}
