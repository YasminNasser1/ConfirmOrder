using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Interfaces;

public interface IOrderQueryService
{
    Task<Result<DashboardStatsDto>> GetDashboardStatsAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<OrderListItemDto>>> GetOrdersAsync(OrderStatus? statusFilter = null, CancellationToken cancellationToken = default);
    Task<Result<PagedResult<OrderListItemDto>>> GetOrdersPagedAsync(OrderQueryParameters filter, CancellationToken cancellationToken = default);
    Task<Result<OrderDetailsDto>> GetOrderDetailsAsync(Guid orderId, CancellationToken cancellationToken = default);
}
