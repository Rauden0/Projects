using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace BusinessLayer.Service;

public class CurrentUserService : ICurrentUserService
{
    private const string AdminRole = "Admin";
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserService _userService;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, IUserService userService)
    {
        _httpContextAccessor = httpContextAccessor;
        _userService = userService;
    }

    public async Task<CurrentUser?> GetAsync()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return null;

        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity.Name;
        int? userId = string.IsNullOrEmpty(email)
            ? null
            : (await _userService.GetUserByEmailAsync(email)).Match<int?>(u => u.Id, _ => null);

        return new CurrentUser(userId, principal.IsInRole(AdminRole));
    }
}
