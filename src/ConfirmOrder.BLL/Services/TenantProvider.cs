using ConfirmOrder.Shared.Common;

namespace ConfirmOrder.BLL.Services;

public class TenantProvider : ITenantProvider
{
    private Guid? _currentTenantId;

    public Guid? CurrentTenantId => _currentTenantId;

    public void SetTenant(Guid tenantId) => _currentTenantId = tenantId;

    public void ClearTenant() => _currentTenantId = null;
}
