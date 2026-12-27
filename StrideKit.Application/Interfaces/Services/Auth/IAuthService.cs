using StrideKit.Application.DTOs.Requests.Auth;
using StrideKit.Application.DTOs.Responses.Auth;

namespace StrideKit.Application.Interfaces.Services.Auth
{
    public interface IAuthService
    {
        Task<UserResponse> RegisterAsync(RegisterRequest registerRequest);

        Task<UserResponse> LoginAsync(LoginRequest loginRequest);

        Task LogoutAsync();
    }
}
