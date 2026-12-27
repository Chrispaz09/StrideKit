using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrideKit.Api.IntegrationTests.Fixtures;
using StrideKit.Application.DTOs.Requests.Auth;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Infrastructure.Persistence;
using Xunit;

namespace StrideKit.Api.IntegrationTests.Auth;

public class AuthApiTests(StrideKitApiFactory factory) : IClassFixture<StrideKitApiFactory>, IAsyncLifetime
{
    private const string Username = "TrailRunner";
    private const string Password = "Stride!2026";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly HttpClient _client = factory.CreateClient();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Register_Login_Me_Logout_OnlyAuthenticatesTheSigningInClient()
    {
        var id = await RegisterAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
            var user = await context.Users.AsNoTracking().SingleAsync(Token);
            Assert.Equal(id, user.Id);
            Assert.Equal(Username, user.UserName);
            Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
            Assert.DoesNotContain(Password, user.PasswordHash);
        }

        using var login = await _client.PostAsJsonAsync("/api/auth/login", new { Username, Password }, Token);
        Assert.Equal(id, await AssertUserAsync(login));
        Assert.Contains(login.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal));

        using var other = factory.CreateClient();
        using var anonymous = await other.GetAsync("/api/auth/me", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var denied = await other.PostAsync("/api/auth/logout", null, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using var me = await _client.GetAsync("/api/auth/me", Token);
        Assert.Equal(id, await AssertUserAsync(me));
        using var logout = await _client.PostAsync("/api/auth/logout", null, Token);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Empty(await logout.Content.ReadAsByteArrayAsync(Token));
        using var after = await _client.GetAsync("/api/auth/me", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateUsernameIgnoringCase_PreservesOriginalAccount()
    {
        var id = await RegisterAsync();
        using var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { Username = "trailrunner", Password }, Token);
        var problem = await AssertProblemAsync(response);
        Assert.Equal("User registration failed.", problem.GetProperty("detail").GetString());
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
        Assert.Equal(id, await context.Users.Select(user => user.Id).SingleAsync(Token));
    }

    [Theory]
    [InlineData(null, Password, "Username")]
    [InlineData(Username, null, "Password")]
    public async Task Register_NullRequiredValue_ReturnsFieldError(string? username, string? password, string field)
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { username, password }, Token);
        var problem = await AssertProblemAsync(response);
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(field).EnumerateArray());
    }

    [Theory]
    [InlineData("Stride!Only", "digit")]
    [InlineData("Ab1!", "at least 6")]
    public async Task RegisterAsync_PasswordPolicyViolation_ReportsRequirement(string password, string requirement)
    {
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var error = await Assert.ThrowsAsync<RegistrationFailedException>(() =>
            service.RegisterAsync(new RegisterRequest { Username = Username, Password = password }));
        Assert.Contains(error.Errors, message => message.Contains(requirement, StringComparison.OrdinalIgnoreCase));
        var context = scope.ServiceProvider.GetRequiredService<StrideKitDbContext>();
        Assert.False(await context.Users.AnyAsync(Token));
    }

    [Fact]
    public async Task Register_MissingDigit_ReturnsPasswordValidationFeedback()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { Username, Password = "Stride!Only" }, Token);
        var problem = await AssertProblemAsync(response);
        Assert.Contains("digit", problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(Username, "Wrong!123")]
    [InlineData("UnknownRunner", Password)]
    public async Task Login_InvalidCredentials_ReturnsSameGenericErrorAndLeavesClientAnonymous(
        string username, string password)
    {
        await RegisterAsync();
        using var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username, password }, Token);
        var problem = await AssertProblemAsync(response);
        Assert.Equal("Invalid username or password.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain(username, problem.GetRawText(), StringComparison.OrdinalIgnoreCase);
        using var me = await _client.GetAsync("/api/auth/me", Token);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    private async Task<string> RegisterAsync()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/register", new { Username, Password }, Token);
        return await AssertUserAsync(response);
    }

    private static async Task<string> AssertUserAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(new[] { "id", "username" }, body.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(Username, body.GetProperty("username").GetString());
        var id = body.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        return id;
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        return problem;
    }
}
