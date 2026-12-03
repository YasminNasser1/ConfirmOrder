using ConfirmOrder.DAL.Entities;

namespace ConfirmOrder.BLL.Interfaces;

public interface IPlatformStoreSyncStrategy
{
    bool CanHandle(TenantIntegration integration);
    Task<bool> SyncAsync(Order order, TenantIntegration integration, string? note, CancellationToken cancellationToken = default);
}
