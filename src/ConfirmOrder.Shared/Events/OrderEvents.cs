using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.Events;

public record OrderCreatedEvent(
    Guid OrderId,
    Guid TenantId);

public record OrderStatusUpdatedEvent(
    Guid OrderId,
    Guid TenantId,
    OrderStatus NewStatus,
    string? Note);
