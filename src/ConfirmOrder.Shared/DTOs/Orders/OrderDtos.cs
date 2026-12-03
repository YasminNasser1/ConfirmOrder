using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.DTOs.Orders;

public record ParsedOrderItemDto(
    string ProductName,
    string? Variant,
    int Quantity,
    decimal UnitPrice);

public record ParsedOrderDto(
    string ExternalOrderId,
    string OrderNumber,
    string CustomerName,
    string CustomerPhone,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<ParsedOrderItemDto> Items,
    string? CustomerNotes);

public record IngestOrderResultDto(
    Guid OrderId,
    string OrderNumber,
    OrderStatus Status,
    bool IsDuplicate);
