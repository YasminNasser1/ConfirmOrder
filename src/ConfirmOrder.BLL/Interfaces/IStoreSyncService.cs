using ConfirmOrder.DAL.Entities;

namespace ConfirmOrder.BLL.Interfaces;

public interface IStoreSyncService
{
    Task<bool> SyncOrderUpdateAsync(Order order, TenantIntegration integration, string? note, CancellationToken cancellationToken = default);
}
