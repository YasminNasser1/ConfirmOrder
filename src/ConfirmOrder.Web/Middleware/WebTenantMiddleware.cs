using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;

namespace ConfirmOrder.Web.Middleware;

public class WebTenantMiddleware
{
    private readonly RequestDelegate _next;

    public WebTenantMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantProvider tenantProvider)
    {
        var tenantClaim = context.User.FindFirst(AuthClaimTypes.TenantId)?.Value;
        if (Guid.TryParse(tenantClaim, out var tenantId))
        {
            tenantProvider.SetTenant(tenantId);
        }

        await _next(context);
    }
}
