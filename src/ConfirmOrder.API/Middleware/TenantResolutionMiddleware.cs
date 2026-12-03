using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;

namespace ConfirmOrder.API.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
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
