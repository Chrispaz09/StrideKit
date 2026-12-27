using StrideKit.Application.Interfaces.Services.Auth;
using System.Security.Claims;

namespace StrideKit.Api.Services.Auth
{
    public class CurrentUserService : ICurrentUserService
    {
        public string UserId => _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }
    }
}
