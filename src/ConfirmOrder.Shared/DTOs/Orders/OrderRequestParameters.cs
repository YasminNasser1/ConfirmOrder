using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.DTOs.Orders;

public class OrderQueryParameters : PaginationFilter
{
    public OrderStatus? Status { get; set; }
}

public record WebhookIngestionRequest(
    Guid TenantId,
    PlatformType Platform,
    string RawBody,
    IReadOnlyDictionary<string, string> Headers);

public record SimulateOrderRequest(
    string? CustomerName = null,
    string? CustomerPhone = null,
    string? ProductName = null,
    decimal? TotalAmount = null);

public record SimulateCustomerActionRequest(
    Guid OrderId,
    string CustomerPhone,
    string? ButtonId = null,
    string? TextBody = null);
