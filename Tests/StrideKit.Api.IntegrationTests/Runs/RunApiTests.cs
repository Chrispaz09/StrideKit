using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using StrideKit.Api.IntegrationTests.Fixtures;
using StrideKit.Application.DTOs.Responses.Runs;
using StrideKit.Application.DTOs.Responses.Shoes;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Domain.Enums;
using Xunit;

namespace StrideKit.Api.IntegrationTests.Runs;

public sealed class RunApiTests(StrideKitApiFactory factory) : IClassFixture<StrideKitApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/runs";
    private const string Start = "2026-01-12T07:00:00-06:00";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly HttpClient _client = factory.CreateClient();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private static async Task SignInAsync(HttpClient client, string username = "Owner")
    {
        var credentials = new { username, password = "Stride!2026" };
        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials, Token);
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials, Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private static JsonObject Body(int? shoeId = null, double meters = 1609.344) => new()
    {
        ["title"] = "Morning run",
        ["startTime"] = Start,
        ["activityType"] = (int)ActivityType.Long,
        ["distanceMeters"] = meters,
        ["durationSeconds"] = 600,
        ["shoeId"] = shoeId
    };

    private static async Task<string?> ProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal((int)status, json.GetProperty("status").GetInt32());
            return json.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
        }
    }

    private async Task<RunResponse> CreateAsync(JsonObject body)
    {
        using var response = await _client.PostAsJsonAsync(Route, body, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.False(json.TryGetProperty("userId", out _));
        Assert.False(json.TryGetProperty("externalActivityId", out _));
        var run = json.Deserialize<RunResponse>(JsonSerializerOptions.Web)!;
        Assert.True(run.Id > 0);
        Assert.Equal($"{Route}/{run.Id}", response.Headers.Location?.AbsolutePath);
        return run;
    }

    private async Task<RunResponse> UpdateAsync(int id, JsonObject body)
    {
        using var response = await _client.PutAsJsonAsync($"{Route}/{id}", body, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RunResponse>(Token))!;
    }

    private static async Task<int> AddShoeAsync(HttpClient client, double startingMileage)
    {
        var body = new { brand = "Test", model = "Road", startingMileage, suggestedReplacementMileage = 400 };
        using var response = await client.PostAsJsonAsync("/api/shoes", body, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var shoe = await response.Content.ReadFromJsonAsync<ShoeResponse>(Token);
        Assert.NotNull(shoe);
        Assert.Equal(startingMileage, shoe.CurrentMileage);
        return shoe.Id;
    }

    private async Task CheckMileageAsync(int id, double expected, bool archived = false)
    {
        var detail = await _client.GetFromJsonAsync<ShoeResponse>($"/api/shoes/{id}", Token);
        Assert.NotNull(detail);
        Assert.Equal(expected, detail.CurrentMileage, 8);
        Assert.Equal(400, detail.SuggestedReplacementMileage);
        var list = await _client.GetFromJsonAsync<ShoeResponse[]>($"/api/shoes?archived={archived}", Token);
        var row = Assert.Single(list!, s => s.Id == id);
        Assert.Equal(expected, row.CurrentMileage, 8);
        Assert.Equal(detail.StartingMileage, row.StartingMileage);
    }

    [Fact]
    public async Task Anonymous_AllActionsReturn401WithoutRedirect()
    {
        using var owner = factory.CreateClient();
        await SignInAsync(owner);
        using var created = await owner.PostAsJsonAsync(Route, Body(), Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var location = created.Headers.Location!;
        using var list = await _client.GetAsync(Route, Token);
        using var detail = await _client.GetAsync(location, Token);
        using var create = await _client.PostAsJsonAsync(Route, Body(), Token);
        using var update = await _client.PutAsJsonAsync(location, Body(meters: 5000), Token);
        using var delete = await _client.DeleteAsync(location, Token);
        foreach (var response in new[] { list, detail, create, update, delete })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.StartsWith(Route, response.RequestMessage!.RequestUri!.AbsolutePath);
        }
        var page = await owner.GetFromJsonAsync<RunListResponse>(Route, Token);
        Assert.Equal(1, page!.Summary.Count);
        Assert.Equal(1609.344, Assert.Single(page.Items).DistanceMeters);
    }

    [Fact]
    public async Task AuthenticatedWithoutOwnerId_ReturnsUnauthorized()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped(_ => Mock.Of<ICurrentUserService>(current => current.UserId == string.Empty))));
        using var client = host.CreateClient(factory.ClientOptions);
        await SignInAsync(client);
        await ProblemAsync(await client.GetAsync(Route, Token), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WithoutShoe_CreateReadReplaceAndPermanentlyDelete()
    {
        await SignInAsync(_client);
        var body = Body();
        body.Remove("shoeId");
        body["elapsedSeconds"] = 630;
        body["notes"] = "Hill";
        var run = await CreateAsync(body);
        var url = $"{Route}/{run.Id}";
        var saved = await _client.GetFromJsonAsync<RunResponse>(url, Token);
        Assert.NotNull(saved);
        Assert.Null(saved.ShoeId);
        Assert.Equal(RunSource.Manual, saved.Source);
        Assert.Equal(ActivityType.Long, saved.ActivityType);
        Assert.Equal(TimeSpan.FromHours(-6), saved.StartTime.Offset);
        Assert.Equal(run.DateAdded, saved.DateAdded);
        Assert.Equal(630, saved.ElapsedSeconds);
        Assert.Equal(600, saved.AveragePaceSecondsPerMile, 8);
        Assert.Equal("Hill", saved.Notes);

        var edited = await UpdateAsync(run.Id, Body(meters: 2000));
        Assert.Equal(300, edited.AveragePaceSecondsPerKilometer);
        Assert.Null(edited.Notes);
        Assert.Equal(run.DateAdded, edited.DateAdded);
        using var delete = await _client.DeleteAsync(url, Token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await delete.Content.ReadAsByteArrayAsync(Token));
        await ProblemAsync(await _client.GetAsync(url, Token), HttpStatusCode.NotFound);
        await ProblemAsync(await _client.DeleteAsync(url, Token), HttpStatusCode.NotFound);
        var empty = await _client.GetFromJsonAsync<RunListResponse>(Route, Token);
        Assert.Empty(empty!.Items);
        Assert.Equal(0, empty.Summary.Count);
        Assert.Null(empty.Summary.AveragePaceSecondsPerMile);
        using var scope = factory.Services.CreateScope();
        Assert.False(await factory.VerifiedContext(scope).Runs.AnyAsync(r => r.Id == run.Id, Token));
    }

    [Fact]
    public async Task ForeignRunsAndShoes_AreIndistinguishableFromMissingResources()
    {
        await SignInAsync(_client);
        var pair = await AddShoeAsync(_client, 10);
        var run = await CreateAsync(Body(pair));
        using var other = factory.CreateClient();
        await SignInAsync(other, "Second");
        var otherPair = await AddShoeAsync(other, 5);
        var url = $"{Route}/{run.Id}";
        var missing = await ProblemAsync(await other.GetAsync($"{Route}/{int.MaxValue}", Token), HttpStatusCode.NotFound);
        Assert.False(string.IsNullOrWhiteSpace(missing));
        Assert.Equal(missing, await ProblemAsync(await other.GetAsync(url, Token), HttpStatusCode.NotFound));
        Assert.Equal(missing, await ProblemAsync(await other.PutAsJsonAsync(url, Body(), Token), HttpStatusCode.NotFound));
        Assert.Equal(missing, await ProblemAsync(await other.DeleteAsync(url, Token), HttpStatusCode.NotFound));
        foreach (var id in new[] { otherPair, int.MaxValue })
        {
            Assert.Equal(missing, await ProblemAsync(await _client.PostAsJsonAsync(Route, Body(id), Token), HttpStatusCode.NotFound));
            Assert.Equal(missing, await ProblemAsync(await _client.PutAsJsonAsync(url, Body(id), Token), HttpStatusCode.NotFound));
        }
        var page = await other.GetFromJsonAsync<RunListResponse>(Route, Token);
        Assert.Empty(page!.Items);
        Assert.Equal(0, page.Summary.Count);
        Assert.Equal(pair, (await _client.GetFromJsonAsync<RunResponse>(url, Token))!.ShoeId);
        await CheckMileageAsync(pair, 11);
    }

    [Fact]
    public async Task ShoeMileage_FollowsAssignmentDistanceReassignmentAndRemoval()
    {
        await SignInAsync(_client);
        var first = await AddShoeAsync(_client, 10);
        var second = await AddShoeAsync(_client, 4);
        var run = await CreateAsync(Body());

        async Task CheckBoth(double a, double b)
        {
            await CheckMileageAsync(first, a);
            await CheckMileageAsync(second, b);
        }

        await CheckBoth(10, 4);
        await UpdateAsync(run.Id, Body(first));
        await CheckBoth(11, 4);
        await UpdateAsync(run.Id, Body(first, 3218.688));
        await CheckBoth(12, 4);
        await UpdateAsync(run.Id, Body(second, 3218.688));
        await CheckBoth(10, 6);
        await UpdateAsync(run.Id, Body(null, 3218.688));
        await CheckBoth(10, 4);
        await UpdateAsync(run.Id, Body(second, 3218.688));
        await CheckBoth(10, 6);
        using var deleted = await _client.DeleteAsync($"{Route}/{run.Id}", Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await CheckBoth(10, 4);
    }

    [Theory]
    [InlineData("archive")]
    [InlineData("retire")]
    public async Task HistoricalShoes_PreserveLinksAndAllowExplicitRunDeletion(string action)
    {
        await SignInAsync(_client);
        var id = await AddShoeAsync(_client, 10);
        var run = await CreateAsync(Body(id));
        var edit = new { brand = "Test", model = "Road", startingMileage = 20, suggestedReplacementMileage = 400 };
        using var updated = await _client.PutAsJsonAsync($"/api/shoes/{id}", edit, Token);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(21, (await updated.Content.ReadFromJsonAsync<ShoeResponse>(Token))!.CurrentMileage, 8);
        using var status = await _client.PatchAsync($"/api/shoes/{id}/{action}", null, Token);
        Assert.Equal(HttpStatusCode.NoContent, status.StatusCode);
        var archived = action == "archive";
        await CheckMileageAsync(id, 21, archived);
        var url = $"{Route}/{run.Id}";
        Assert.Equal(id, (await _client.GetFromJsonAsync<RunResponse>(url, Token))!.ShoeId);
        var historical = await CreateAsync(Body(id, 3218.688));
        await CheckMileageAsync(id, 23, archived);

        if (archived)
        {
            var late = Body(id);
            late["startTime"] = DateTimeOffset.UtcNow.AddDays(1);
            await ProblemAsync(await _client.PostAsJsonAsync(Route, late, Token), HttpStatusCode.Conflict);
            await ProblemAsync(await _client.PutAsJsonAsync(url, late, Token), HttpStatusCode.Conflict);
        }

        using var deleted = await _client.DeleteAsync(url, Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await CheckMileageAsync(id, 22, archived);
        var page = await _client.GetFromJsonAsync<RunListResponse>($"{Route}?shoeId={id}", Token);
        Assert.Equal(historical.Id, Assert.Single(page!.Items).Id);
        Assert.Equal(1, page.Summary.Count);
        Assert.Equal(3218.688, page.Summary.TotalDistanceMeters, 8);
        Assert.Equal(600, page.Summary.TotalDurationSeconds);
        Assert.Equal(300, page.Summary.AveragePaceSecondsPerMile!.Value, 8);
        using var me = await _client.GetAsync("/api/auth/me", Token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task ConcurrentDeletion_OneRequestSucceedsAndOneReturnsNotFound()
    {
        await SignInAsync(_client);
        var run = await CreateAsync(Body());
        var url = $"{Route}/{run.Id}";
        var responses = await Task.WhenAll(_client.DeleteAsync(url, Token), _client.DeleteAsync(url, Token));
        using var first = responses[0];
        using var second = responses[1];
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task InvalidPayloads_ReturnProblemDetailsAndLeaveExistingRunUnchanged()
    {
        await SignInAsync(_client);
        var run = await CreateAsync(Body());
        var url = $"{Route}/{run.Id}";
        using var malformed = new StringContent("{", Encoding.UTF8, "application/json");
        await ProblemAsync(await _client.PostAsync(Route, malformed, Token), HttpStatusCode.BadRequest);
        foreach (var field in new[] { "title", "activityType", "startTime", "distanceMeters", "durationSeconds" })
        {
            var missing = Body();
            missing.Remove(field);
            await ProblemAsync(await _client.PostAsJsonAsync(Route, missing, Token), HttpStatusCode.BadRequest);
        }

        var omitted = Body();
        omitted.Remove("shoeId");
        await ProblemAsync(await _client.PutAsJsonAsync(url, omitted, Token), HttpStatusCode.BadRequest);
        foreach (var field in new[] { "userId", "source", "externalActivityId", "dateAdded" })
        {
            var injected = Body();
            injected[field] = "spoofed";
            await ProblemAsync(await _client.PostAsJsonAsync(Route, injected, Token), HttpStatusCode.BadRequest);
            await ProblemAsync(await _client.PutAsJsonAsync(url, injected, Token), HttpStatusCode.BadRequest);
        }

        var noOffset = Body();
        noOffset["startTime"] = "2026-01-12T07:00:00";
        await ProblemAsync(await _client.PostAsJsonAsync(Route, noOffset, Token), HttpStatusCode.BadRequest);
        await ProblemAsync(await _client.PutAsJsonAsync(url, Body(meters: 0), Token), HttpStatusCode.BadRequest);
        await ProblemAsync(await _client.GetAsync(Route + "/0", Token), HttpStatusCode.BadRequest);
        await ProblemAsync(await _client.DeleteAsync(Route + "/-1", Token), HttpStatusCode.BadRequest);
        var page = await _client.GetFromJsonAsync<RunListResponse>(Route, Token);
        Assert.Equal(run.Id, Assert.Single(page!.Items).Id);
        Assert.Equal(run.DistanceMeters, page.Summary.TotalDistanceMeters);
    }

    [Fact]
    public async Task CombinedFilters_UseMatchingTotalsAcrossTiesAndBeyondLastPage()
    {
        await SignInAsync(_client);
        var pair = await AddShoeAsync(_client, 10);
        var first = await CreateAsync(Body(pair, 1000));
        var tied = Body(pair, 3000);
        tied["startTime"] = "2026-01-12T13:00:00Z";
        tied["durationSeconds"] = 900;
        tied["elapsedSeconds"] = 1000;
        var second = await CreateAsync(tied);

        var excluded = Body(pair, 500);
        excluded["startTime"] = "2026-01-12T12:59:59.9999999Z";
        await CreateAsync(excluded);
        excluded["startTime"] = "2026-01-12T09:00:00-05:00";
        await CreateAsync(excluded);
        excluded["startTime"] = Start;
        excluded["activityType"] = (int)ActivityType.Easy;
        await CreateAsync(excluded);
        await CreateAsync(Body(meters: 2000));

        var bounds = $"from=2026-01-12T15:00:00%2B02:00&to=2026-01-12T14:00:00Z&shoeId={pair}";
        var query = $"{Route}?{bounds}&activityType=3&pageSize=1";
        var expected = new RunSummaryResponse(2, 4000, 1500, 603.504, 375, 4000d / 1500);
        for (var page = 1; page <= 3; page++)
        {
            var result = await _client.GetFromJsonAsync<RunListResponse>($"{query}&page={page}", Token);
            Assert.NotNull(result);
            Assert.Equal(page, result.Page);
            Assert.Equal(1, result.PageSize);
            Assert.Equal(expected.Count, result.Summary.Count);
            Assert.Equal(expected.TotalDistanceMeters, result.Summary.TotalDistanceMeters);
            Assert.Equal(expected.TotalDurationSeconds, result.Summary.TotalDurationSeconds);
            Assert.Equal(603.504, result.Summary.AveragePaceSecondsPerMile!.Value, 8);
            Assert.Equal(expected.AveragePaceSecondsPerKilometer, result.Summary.AveragePaceSecondsPerKilometer);
            Assert.Equal(expected.AverageSpeedMetersPerSecond, result.Summary.AverageSpeedMetersPerSecond);
            if (page == 3)
                Assert.Empty(result.Items);
            else
                Assert.Equal(page == 1 ? second.Id : first.Id, Assert.Single(result.Items).Id);
        }

        var allTypes = await _client.GetFromJsonAsync<RunListResponse>($"{Route}?{bounds}", Token);
        Assert.Equal(3, allTypes!.Summary.Count);
        Assert.Equal(4500, allTypes.Summary.TotalDistanceMeters);
        var easy = await _client.GetFromJsonAsync<RunListResponse>($"{Route}?activityType=1", Token);
        Assert.Equal(ActivityType.Easy, Assert.Single(easy!.Items).ActivityType);
        Assert.Equal(500, easy.Summary.TotalDistanceMeters);
        var noMatches = await _client.GetFromJsonAsync<RunListResponse>($"{Route}?activityType=9", Token);
        Assert.Empty(noMatches!.Items);
        Assert.Equal(new RunSummaryResponse(0, 0, 0, null, null, null), noMatches.Summary);
    }

    [Fact]
    public async Task Summary_UsesLongTimerTotalsAndExcludesAnotherOwnersActivity()
    {
        await SignInAsync(_client);
        var longRun = Body(meters: 1000);
        longRun["durationSeconds"] = int.MaxValue;
        await CreateAsync(longRun);
        await CreateAsync(Body(meters: 2000));
        using var other = factory.CreateClient();
        await SignInAsync(other, "Other");
        var foreignShoe = await AddShoeAsync(other, 5);
        using var created = await other.PostAsJsonAsync(Route, Body(foreignShoe, 9000), Token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var result = await _client.GetFromJsonAsync<RunListResponse>(Route, Token);
        Assert.NotNull(result);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.Summary.Count);
        Assert.Equal(3000, result.Summary.TotalDistanceMeters);
        Assert.Equal(int.MaxValue + 600L, result.Summary.TotalDurationSeconds);
        foreach (var shoeId in new[] { foreignShoe, int.MaxValue })
        {
            var page = await _client.GetFromJsonAsync<RunListResponse>($"{Route}?shoeId={shoeId}", Token);
            Assert.Empty(page!.Items);
            Assert.Equal(new RunSummaryResponse(0, 0, 0, null, null, null), page.Summary);
        }
    }

    [Fact]
    public async Task InvalidRangesFiltersAndOffsets_ReturnBadRequest()
    {
        await SignInAsync(_client);
        foreach (var filter in new[]
        {
            "page=0", "page=-1", "pageSize=0", "pageSize=-1", "page=2147483647&pageSize=100",
            "shoeId=0", "activityType=0", "activityType=unknown",
            "from=2026-01-12T13:00:00Z&to=2026-01-12T07:00:00-06:00",
            "from=2026-01-12T14:00:00Z&to=2026-01-12T13:00:00Z"
        })
            await ProblemAsync(await _client.GetAsync($"{Route}?{filter}", Token), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Query_BindsOffsetBoundsAndActivityTypeForBothItemsAndTotals()
    {
        await SignInAsync(_client);
        var first = await CreateAsync(Body(meters: 1000));
        var next = Body(meters: 3000);
        next["startTime"] = "2026-01-12T14:00:00Z";
        var second = await CreateAsync(next);
        var easy = Body();
        easy["activityType"] = (int)ActivityType.Easy;
        await CreateAsync(easy);

        var query = Route + "?activityType=3&from=2026-01-12T15:00:00%2B02:00&to=2026-01-12T15:00:00Z&pageSize=1";
        var page = await _client.GetFromJsonAsync<RunListResponse>(query, Token);
        Assert.Equal(second.Id, Assert.Single(page!.Items).Id);
        Assert.Equal(2, page.Summary.Count);
        Assert.Equal(4000, page.Summary.TotalDistanceMeters);
        Assert.Equal(300, page.Summary.AveragePaceSecondsPerKilometer);
        var later = await _client.GetFromJsonAsync<RunListResponse>(query + "&page=2", Token);
        Assert.Equal(first.Id, Assert.Single(later!.Items).Id);
        Assert.Equal(page.Summary, later.Summary);

        foreach (var invalid in new[] { "from=2026-01-12", "to=2026-01-12T07:00:00", "activityType=99", "pageSize=101" })
            await ProblemAsync(await _client.GetAsync($"{Route}?{invalid}", Token), HttpStatusCode.BadRequest);
    }
}
