using System.Security.Claims;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ConfirmOrder.Web.Services;

public interface IWebCookieAuthService
{
    Task SignInAsync(HttpContext httpContext, AuthResponse auth);
    Task SignOutAsync(HttpContext httpContext);
}

public class WebCookieAuthService : IWebCookieAuthService
{
    public async Task SignInAsync(HttpContext httpContext, AuthResponse auth)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, auth.UserId.ToString()),
            new(ClaimTypes.Name, auth.FullName),
            new(ClaimTypes.Email, auth.Email),
            new(ClaimTypes.Role, auth.Role.ToString())
        };

        if (auth.TenantId.HasValue)
            claims.Add(new Claim(AuthClaimTypes.TenantId, auth.TenantId.Value.ToString()));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
    }

    public Task SignOutAsync(HttpContext httpContext)
        => httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
