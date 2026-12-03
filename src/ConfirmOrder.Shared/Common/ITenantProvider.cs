namespace ConfirmOrder.Shared.Common;

/// <summary>
/// Provides the current TenantId for the active execution scope (HTTP request or background worker).
/// </summary>
public interface ITenantProvider
{
    Guid? CurrentTenantId { get; }
    void SetTenant(Guid tenantId);
    void ClearTenant();
}
