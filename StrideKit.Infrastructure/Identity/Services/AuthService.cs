using Microsoft.AspNetCore.Identity;
using StrideKit.Application.DTOs.Requests.Auth;
using StrideKit.Application.DTOs.Responses.Auth;
using StrideKit.Application.Exceptions;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Infrastructure.Identity.Entities;

namespace StrideKit.Infrastructure.Identity.Services
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager;

        private readonly SignInManager<ApplicationUser> _signInManager;

        public AuthService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public async Task<UserResponse> LoginAsync(LoginRequest loginRequest)
        {
            var user = await _userManager.FindByNameAsync(loginRequest.Username);

            if(user is null)
            {
                throw new LoginFailedException();
            }

            var result = await _signInManager.PasswordSignInAsync(user, loginRequest.Password, isPersistent: false, lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                throw new LoginFailedException();
            }

            return new UserResponse()
            {
                Id = user.Id,
                Username = user.UserName
            };
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }

        public async Task<UserResponse> RegisterAsync(RegisterRequest registerRequest)
        {
            var user = new ApplicationUser()
            {
                UserName = registerRequest.Username,
            };

            var result = await _userManager.CreateAsync(user, registerRequest.Password);

            if(!result.Succeeded)
            {
                var passwordErrors = result.Errors
                    .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
                    .Select(error => error.Description);
                throw new RegistrationFailedException(passwordErrors);
            }

            return new UserResponse()
            {

                Username = user.UserName,
                Id = user.Id
            };
        }
    }
}
