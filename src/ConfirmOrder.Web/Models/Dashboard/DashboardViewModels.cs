using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Integrations;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Web.Models.Dashboard;

public class DashboardIndexViewModel
{
    public DashboardStatsDto? Stats { get; init; }
    public PagedResult<OrderListItemDto> RecentOrders { get; init; } = new();
    public OrderStatus? SelectedStatus { get; init; }
    public string? SearchQuery { get; init; }
}

public class OrdersListViewModel
{
    public OrderStatus? SelectedStatus { get; init; }
    public string? SearchQuery { get; init; }
    public PagedResult<OrderListItemDto> Orders { get; init; } = new();
}

public class IntegrationsViewModel
{
    public PagedResult<IntegrationResponse> Integrations { get; init; } = new();
    public string? SearchQuery { get; init; }
    public string MetaAppId { get; init; } = string.Empty;
    public string EmbeddedSignupConfigId { get; init; } = string.Empty;
}

public class PaginationViewModel
{
    public string ActionName { get; init; } = "Index";
    public string ItemLabel { get; init; } = "طلب";
    public int PageNumber { get; init; } = 1;
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public int FirstItemIndex { get; init; }
    public int LastItemIndex { get; init; }
    public bool HasPreviousPage { get; init; }
    public bool HasNextPage { get; init; }
    public OrderStatus? SelectedStatus { get; init; }
    public string? SearchQuery { get; init; }

    public static PaginationViewModel FromPagedResult<T>(
        PagedResult<T> paged,
        string actionName,
        string itemLabel = "طلب",
        OrderStatus? selectedStatus = null,
        string? searchQuery = null)
    {
        return new PaginationViewModel
        {
            ActionName = actionName,
            ItemLabel = itemLabel,
            PageNumber = paged.PageNumber,
            TotalPages = paged.TotalPages,
            TotalCount = paged.TotalCount,
            FirstItemIndex = paged.FirstItemIndex,
            LastItemIndex = paged.LastItemIndex,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage,
            SelectedStatus = selectedStatus,
            SearchQuery = searchQuery
        };
    }
}

public class OrdersTableViewModel
{
    public IReadOnlyList<OrderListItemDto> Items { get; init; } = [];
    public string TableId { get; init; } = "ordersTable";
    public bool ShowStoreSyncColumn { get; init; }
}
