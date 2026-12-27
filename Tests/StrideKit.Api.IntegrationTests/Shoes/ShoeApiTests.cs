using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using StrideKit.Application.DTOs.Responses.Shoes;
using StrideKit.Application.Interfaces.Services;
using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StrideKit.Api.IntegrationTests.Fixtures;
using StrideKit.Infrastructure.Persistence;
using Xunit;

namespace StrideKit.Api.IntegrationTests.Shoes;

public class ShoeHostTests
{
    [Fact]
    public async Task TestHost_UsesOnlyGeneratedSqlServerCatalog()
    {
        await using var factory = new StrideKitApiFactory();
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<StrideKitDbContext>().Database;

        Assert.Equal("Testing", services.GetRequiredService<IHostEnvironment>().EnvironmentName);
        Assert.Equal(factory.ConnectionString,
            services.GetRequiredService<IConfiguration>().GetConnectionString("StrideKitDb"));
        Assert.True(database.IsSqlServer());
        factory.Validate(database.GetDbConnection());
        Assert.Equal(System.Data.ConnectionState.Closed, database.GetDbConnection().State);
    }

    [Theory]
    [InlineData("Data Source", "invalid-server")]
    [InlineData("Data Source", "")]
    [InlineData("Initial Catalog", "other-catalog")]
    [InlineData("Initial Catalog", "")]
    [InlineData("AttachDbFilename", "other.mdf")]
    [InlineData("Failover Partner", "other-server")]
    [InlineData("Integrated Security", "false")]
    public async Task ConnectionGuard_RejectsChangedTarget(string key, string value)
    {
        await using var factory = new StrideKitApiFactory();
        var settings = new SqlConnectionStringBuilder(factory.ConnectionString) { [key] = value };
        using var connection = new SqlConnection(settings.ConnectionString);

        Assert.Throws<InvalidOperationException>(() => factory.Validate(connection));
    }
}

public class ShoeApiTests(StrideKitApiFactory factory) : IClassFixture<StrideKitApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/shoes";
    private readonly HttpClient _client = factory.CreateClient();
    private static readonly object Valid = new { brand = "Stride", model = "Daily" };

    [Theory]
    [InlineData(null)]
    [InlineData("1990-01-01")]
    [InlineData("3000-12-31")]
    public async Task PurchaseDate_Allowed_RoundTripsOnCreateAndUpdate(string? date)
    {
        var body = new { brand = "Stride", model = "Daily", purchaseDate = date };
        var created = await CreateAsync(body);
        Assert.Equal(date, created.PurchaseDate?.ToString("yyyy-MM-dd"));
        var other = await CreateAsync(new { brand = "Test", model = "Second", purchaseDate = "2001-01-01" });
        using var result = await _client.PutAsJsonAsync($"{Route}/{other.Id}", body, Token);
        Assert.Equal(200, (int)result.StatusCode);
        Assert.Equal(created.PurchaseDate, (await GetAsync(other.Id)).PurchaseDate);
    }

    [Theory]
    [InlineData("1989-12-31")]
    [InlineData("3001-01-01")]
    public async Task PurchaseDate_OutsideRange_RejectsBothWrites(string date)
    {
        var shoe = await CreateAsync();
        var body = new { brand = "Test", model = "Daily", purchaseDate = date };
        using var post = await _client.PostAsJsonAsync(Route, body, Token);
        using var put = await _client.PutAsJsonAsync($"{Route}/{shoe.Id}", body, Token);
        foreach (var response in new[] { post, put })
        {
            Assert.Equal(400, (int)response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.True(problem.GetProperty("errors").TryGetProperty("PurchaseDate", out _));
        }
        Assert.Null((await GetAsync(shoe.Id)).PurchaseDate);
        Assert.Single(await ListAsync(""));
    }

    [Fact]
    public async Task RunTypes_KeepNumericIdentitiesAcrossStorageAndApi()
    {
        RunType[] types = [RunType.TempoRun, RunType.Speed, RunType.Raceday, RunType.Workout,
            RunType.LongRun, RunType.EasyRun, RunType.RecoveryRun];
        var created = await CreateAsync(new { brand = "Test", model = "Daily", runTypes = Enumerable.Range(0, 7) });
        Assert.Equal(types, created.RunTypes);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
        var json = await db.Database.SqlQuery<string>(
            $"SELECT RunTypes AS [Value] FROM Shoes WHERE Id = {created.Id}").SingleAsync(Token);
        Assert.Equal(Enumerable.Range(0, 7), JsonSerializer.Deserialize<int[]>(json));
    }

    [Fact]
    public async Task GetAll_MalformedArchivedFlag_ReturnsBadRequest()
    {
        var client = _client;
        using var response = await client.GetAsync("/api/shoes?archived=maybe", TestContext.Current.CancellationToken);
        Assert.Equal(400, (int)response.StatusCode);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("edit")]
    [InlineData("retire")]
    [InlineData("reactivate")]
    [InlineData("archive")]
    [InlineData("restore")]
    public async Task Lookup_NonPositiveIds_ReturnProblemDetails(string operation)
    {
        var client = _client;
        await ShoeApiTests.AssertProblemAsync(client, 0, operation, 400);
        await ShoeApiTests.AssertProblemAsync(client, -1, operation, 400);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(500)]
    public async Task GetById_ServiceThrows_ReturnsProblemDetails(int status)
    {
        const string message = "Synthetic service failure";
        var service = new Mock<IShoeService>();
        service.Setup(s => s.GetShoeByIdAsync(42, It.IsAny<CancellationToken>()))
            .ThrowsAsync(status == 400 ? new DomainValidationException(message) : new Exception(message));

        await using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IShoeService>();
                services.AddSingleton(service.Object);
            }));
        using var client = host.CreateClient(factory.ClientOptions);
        await SignInAsync(client, "HostRunner");

        using var response = await client.GetAsync("/api/shoes/42", TestContext.Current.CancellationToken);

        service.Verify(s => s.GetShoeByIdAsync(42, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var problem = JsonSerializer.Deserialize<JsonElement>(body);
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.Equal(status == 400 ? message : "An unexpected error occurred.", problem.GetProperty("detail").GetString());
        if (status == 500)
        {
            Assert.DoesNotContain(message, body);
            Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("System.Exception", body);
        }
    }
    private string _ownerId = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _ownerId = await SignInAsync(_client, "Owner");
    }

    private static async Task<string> SignInAsync(HttpClient client, string username)
    {
        var credentials = new { username, password = "Stride!2026" };
        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials, Token);
        Assert.Equal(200, (int)registration.StatusCode);
        var id = (await registration.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials, Token);
        Assert.Equal(200, (int)login.StatusCode);
        Assert.Equal(id, (await login.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("id").GetString());
        return id;
    }

    [Theory]
    [InlineData("create")]
    [InlineData("list")]
    [InlineData("archived")]
    [InlineData("get")]
    [InlineData("edit")]
    [InlineData("archive")]
    [InlineData("restore")]
    [InlineData("retire")]
    [InlineData("reactivate")]
    public async Task Anonymous_ReturnsUnauthorized(string operation)
    {
        using var anonymous = factory.CreateClient();
        using var response = operation switch
        {
            "create" => await anonymous.PostAsJsonAsync(Route, Valid, Token),
            "list" => await anonymous.GetAsync(Route, Token),
            "archived" => await anonymous.GetAsync(Route + "?archived=true", Token),
            "get" => await anonymous.GetAsync(Route + "/1", Token),
            "edit" => await anonymous.PutAsJsonAsync(Route + "/1", Valid, Token),
            _ => await anonymous.PatchAsync(Route + "/1/" + operation, null, Token)
        };
        Assert.Equal(401, (int)response.StatusCode);
    }

    [Fact]
    public async Task CreateAndUpdate_IgnoreSuppliedOwner()
    {
        using var other = factory.CreateClient();
        var userId = await SignInAsync(other, "Other");
        var shoe = await CreateAsync(new { brand = "Stride", model = "Daily", userId });
        Assert.Equal(_ownerId, (await StoredAsync(shoe.Id)).UserId);
        using var update = await _client.PutAsJsonAsync($"{Route}/{shoe.Id}",
            new { brand = "Stride", model = "Updated", userId }, Token);
        Assert.Equal(200, (int)update.StatusCode);
        var stored = await StoredAsync(shoe.Id);
        Assert.Equal("Updated", stored.Model);
        Assert.Equal(_ownerId, stored.UserId);
    }

    [Fact]
    public async Task Collections_OnlyIncludeOwnActiveAndArchivedShoes()
    {
        using var other = factory.CreateClient();
        var otherId = await SignInAsync(other, "Other");
        var mine = await CreateAsync();
        using var result = await other.PostAsJsonAsync(Route, Valid, Token);
        Assert.Equal(201, (int)result.StatusCode);
        var theirs = await result.Content.ReadFromJsonAsync<ShoeResponse>(Token);
        Assert.NotNull(theirs);
        Assert.Equal(otherId, (await StoredAsync(theirs.Id)).UserId);
        Assert.Equal(new[] { mine.Id }, await ListAsync(""));
        Assert.Equal(new[] { theirs.Id }, await ListAsync("", other));

        await PatchAsync(mine.Id, "archive");
        using var archive = await other.PatchAsync($"{Route}/{theirs.Id}/archive", null, Token);
        Assert.Equal(204, (int)archive.StatusCode);
        Assert.Equal(new[] { mine.Id }, await ListAsync("?archived=true"));
        Assert.Equal(new[] { theirs.Id }, await ListAsync("?archived=true", other));
    }

    [Theory]
    [InlineData("get", null)]
    [InlineData("get", "archive")]
    [InlineData("edit", null)]
    [InlineData("archive", null)]
    [InlineData("restore", "archive")]
    [InlineData("retire", null)]
    [InlineData("reactivate", "retire")]
    public async Task OtherUsersShoe_ReturnsNotFoundWithoutChanges(string operation, string? preparation)
    {
        using var other = factory.CreateClient();
        await SignInAsync(other, "Other");
        var id = (await CreateAsync()).Id;
        if (preparation != null)
            await PatchAsync(id, preparation);
        var original = await StoredAsync(id);
        await AssertProblemAsync(other, id, operation, 404);
        Assert.Equivalent(original, await StoredAsync(id), strict: true);
    }


    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task GetAll_EmptyDatabase_ReturnsEmptyArray()
    {
        Assert.Empty(await ListAsync(""));
    }

    private async Task<int[]> ListAsync(string query, HttpClient? client = null)
    {
        using var response = await (client ?? _client).GetAsync(Route + query, Token);
        Assert.Equal(200, (int)response.StatusCode);
        var shoes = await response.Content.ReadFromJsonAsync<ShoeResponse[]>(Token);
        return shoes!.Select(s => s.Id).Order().ToArray();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<ShoeResponse> CreateAsync(object? body = null)
    {
        using var response = await _client.PostAsJsonAsync(Route, body ?? Valid, Token);
        Assert.Equal(201, (int)response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ShoeResponse>(Token);
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        var location = response.Headers.Location;
        Assert.NotNull(location);
        Assert.Equal(new Uri(_client.BaseAddress!, $"{Route}/{created.Id}"), new Uri(_client.BaseAddress!, location));
        using var follow = await _client.GetAsync(location, Token);
        Assert.Equal(200, (int)follow.StatusCode);
        var saved = await follow.Content.ReadFromJsonAsync<ShoeResponse>(Token);
        Assert.Equivalent(created, saved, strict: true);
        return created;
    }

    private async Task<ShoeResponse> GetAsync(int id)
    {
        using var response = await _client.GetAsync($"{Route}/{id}", Token);
        Assert.Equal(200, (int)response.StatusCode);
        var shoe = await response.Content.ReadFromJsonAsync<ShoeResponse>(Token);
        Assert.NotNull(shoe);
        Assert.Equal(id, shoe.Id);
        return shoe;
    }

    private async Task PatchAsync(int id, string action)
    {
        using var response = await _client.PatchAsync($"{Route}/{id}/{action}", null, Token);
        Assert.Equal(204, (int)response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
    }

    internal static async Task AssertProblemAsync(HttpClient client, int id, string operation, int expected)
    {
        var path = $"{Route}/{id}";
        using var response = operation switch
        {
            "get" => await client.GetAsync(path, Token),
            "edit" => await client.PutAsJsonAsync(path, new { brand = "Changed", model = "Tempo" }, Token),
            _ => await client.PatchAsync($"{path}/{operation}", null, Token)
        };
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(expected, problem.GetProperty("status").GetInt32());
    }

    private async Task<StrideKit.Domain.Entities.Shoe> StoredAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
        return await db.Shoes.AsNoTracking().SingleAsync(s => s.Id == id, Token);
    }

    [Fact]
    public async Task ArchiveAndRestore_RetiredShoe_PreservesRetirementUntilReactivated()
    {
        var id = (await CreateAsync()).Id;
        await PatchAsync(id, "retire");
        var retired = (await StoredAsync(id)).DateRetired;
        Assert.NotNull(retired);

        await PatchAsync(id, "archive");
        var archived = await GetAsync(id);
        Assert.True(archived.IsArchived);
        Assert.NotNull(archived.DateArchived);
        Assert.Equal(ShoeStatus.Retired, archived.Status);
        Assert.Equal(retired, archived.DateRetired);
        var original = await StoredAsync(id);
        Assert.Equal(archived.DateArchived, original.DateArchived);
        Assert.Equal(retired, original.DateRetired);
        Assert.Equal(ShoeStatus.Retired, original.Status);
        Assert.Empty(await ListAsync(""));
        Assert.Equal(id, Assert.Single(await ListAsync("?archived=true")));

        foreach (var operation in new[] { "edit", "retire", "reactivate" })
        {
            await AssertProblemAsync(_client, id, operation, 409);
            Assert.Equivalent(original, await StoredAsync(id), strict: true);
        }

        await PatchAsync(id, "restore");
        var restored = await GetAsync(id);
        Assert.False(restored.IsArchived);
        Assert.Null(restored.DateArchived);
        Assert.Equal(retired, restored.DateRetired);
        Assert.Equal(ShoeStatus.Retired, restored.Status);
        Assert.Equal(id, Assert.Single(await ListAsync("")));
        Assert.Empty(await ListAsync("?archived=true"));

        await PatchAsync(id, "reactivate");
        var active = await StoredAsync(id);
        Assert.Equal(ShoeStatus.Active, active.Status);
        Assert.Null(active.DateRetired);
    }

    [Fact]
    public async Task GetAll_MixedStates_FiltersOnlyByArchiveDate()
    {
        var active = (await CreateAsync()).Id;
        var retired = (await CreateAsync()).Id;
        var archived = (await CreateAsync()).Id;
        var both = (await CreateAsync()).Id;
        await PatchAsync(retired, "retire");
        await PatchAsync(archived, "archive");
        await PatchAsync(both, "retire");
        await PatchAsync(both, "archive");

        var visible = new[] { active, retired }.Order().ToArray();
        Assert.Equal(visible, await ListAsync(""));
        Assert.Equal(visible, await ListAsync("?archived=false"));
        Assert.Equal(new[] { archived, both }.Order().ToArray(), await ListAsync("?archived=true"));
    }

    [Fact]
    public async Task Lifecycle_RepeatedActions_PreserveDatesAndState()
    {
        var id = (await CreateAsync()).Id;
        foreach (var action in new[] { "retire", "archive", "restore", "reactivate" })
        {
            await PatchAsync(id, action);
            var first = await GetAsync(id);
            await PatchAsync(id, action);
            Assert.Equivalent(first, await GetAsync(id), strict: true);
        }
    }

    [Fact]
    public async Task Update_RetiredShoe_ReplacesDetailsAndPreservesHistory()
    {
        var created = await CreateAsync(new
        {
            brand = new string('B', 100), model = new string('M', 100),
            purchaseDate = "2025-01-02", suggestedReplacementMileage = 300,
            runTypes = new[] { RunType.TempoRun, RunType.LongRun }, notes = new string('N', 2000)
        });
        Assert.Equal(new DateOnly(2025, 1, 2), created.PurchaseDate);
        Assert.Equal(300d, created.SuggestedReplacementMileage);
        Assert.Equal(new[] { RunType.TempoRun, RunType.LongRun }, created.RunTypes);
        await PatchAsync(created.Id, "retire");
        var retired = await GetAsync(created.Id);

        using var result = await _client.PutAsJsonAsync($"{Route}/{created.Id}", new
        {
            brand = "Stride", model = "Tempo", nickName = "Blue", colorway = "Navy",
            image = "blue.jpg", notes = "Track", startingMileage = 42.5,
            purchaseDate = "2025-04-05", suggestedReplacementMileage = (double?)null,
            runTypes = new[] { RunType.EasyRun }
        }, Token);
        Assert.Equal(200, (int)result.StatusCode);
        var saved = await GetAsync(created.Id);
        Assert.Equivalent(await result.Content.ReadFromJsonAsync<ShoeResponse>(Token), saved, strict: true);
        Assert.Equal("Stride", saved.Brand);
        Assert.Equal("Tempo", saved.Model);
        Assert.Equal("Blue", saved.Nickname);
        Assert.Equal("Navy", saved.Colorway);
        Assert.Equal("blue.jpg", saved.Image);
        Assert.Equal("Track", saved.Notes);
        Assert.Equal(42.5, saved.StartingMileage);
        Assert.Equal(new DateOnly(2025, 4, 5), saved.PurchaseDate);
        Assert.Null(saved.SuggestedReplacementMileage);
        Assert.Equal(RunType.EasyRun, Assert.Single(saved.RunTypes));
        Assert.Equal(created.DateAdded, saved.DateAdded);
        Assert.Equal(ShoeStatus.Retired, saved.Status);
        Assert.Equal(retired.DateRetired, saved.DateRetired);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(301)]
    public async Task Create_AtOrAboveSuggestion_RemainsActive(int mileage)
    {
        var shoe = await CreateAsync(new
        {
            brand = "Stride", model = "Daily", startingMileage = mileage, suggestedReplacementMileage = 300
        });
        Assert.Equal((double)mileage, shoe.StartingMileage);
        Assert.Equal(300d, shoe.SuggestedReplacementMileage);
        Assert.Equal(ShoeStatus.Active, shoe.Status);
        Assert.Null(shoe.DateRetired);
    }

    [Theory]
    [InlineData("brand", 0)]
    [InlineData("model", 0)]
    [InlineData("brand", 101)]
    [InlineData("model", 101)]
    [InlineData("nickName", 101)]
    [InlineData("colorway", 101)]
    [InlineData("notes", 2001)]
    [InlineData("startingMileage", -1)]
    [InlineData("suggestedReplacementMileage", 0)]
    [InlineData("runTypes", 0)]
    [InlineData("runTypes", 999)]
    public async Task InvalidCreateAndUpdate_ReturnFieldErrorsWithoutWriting(string field, int value)
    {
        var original = await CreateAsync();
        var request = new Dictionary<string, object?> { ["brand"] = "Other", ["model"] = "New" };
        request[field] = field switch
        {
            "runTypes" => value == 0 ? null : new[] { value },
            "startingMileage" or "suggestedReplacementMileage" => value,
            _ => value == 0 ? "  " : new string('X', value)
        };

        foreach (var create in new[] { true, false })
        {
            using var response = create
                ? await _client.PostAsJsonAsync(Route, request, Token)
                : await _client.PutAsJsonAsync($"{Route}/{original.Id}", request, Token);
            Assert.Equal(400, (int)response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Contains(problem.GetProperty("errors").EnumerateObject(),
                error => error.Name.Equals(field, StringComparison.OrdinalIgnoreCase) &&
                         error.Value.GetArrayLength() > 0);
            Assert.Equal(original.Id, Assert.Single(await ListAsync("")));
            Assert.Equivalent(original, await GetAsync(original.Id), strict: true);
        }
    }

    [Theory]
    [InlineData("get")]
    [InlineData("edit")]
    [InlineData("retire")]
    [InlineData("reactivate")]
    [InlineData("archive")]
    [InlineData("restore")]
    public async Task Lookup_MissingId_ReturnProblemDetails(string operation)
    {
        await AssertProblemAsync(_client, int.MaxValue, operation, 404);
    }
}

