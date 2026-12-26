using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrideKit.Application.DTOs.Requests.Auth;
using StrideKit.Application.DTOs.Responses.Auth;
using StrideKit.Application.Interfaces.Services.Auth;
using System.Security.Claims;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<UserResponse>> RegisterUser(RegisterRequest registerRequest)
    {
        return await _authService.RegisterAsync(registerRequest);
    }

    [HttpPost("login")]
    public async Task<ActionResult<UserResponse>> LoginUser(LoginRequest loginRequest)
    {
        return await _authService.LoginAsync(loginRequest);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<ActionResult> LogoutUser()
    {
        await _authService.LogoutAsync();
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<UserResponse> GetCurrentUser()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var username = User.Identity?.Name;

        if (userId is null || username is null)
        {
            return Unauthorized();
        }

        return Ok(new UserResponse
        {
            Id = userId,
            Username = username
        });
    }
}