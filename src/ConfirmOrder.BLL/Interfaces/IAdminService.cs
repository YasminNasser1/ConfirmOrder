using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Admin;

namespace ConfirmOrder.BLL.Interfaces;

public interface IAdminService
{
    Task<Result<AdminDashboardDto>> GetDashboardAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Result> AddQuotaAsync(AddTenantQuotaRequest request, CancellationToken cancellationToken = default);
    Task<Result> ResetUsageAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<Result> ToggleTenantStatusAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
