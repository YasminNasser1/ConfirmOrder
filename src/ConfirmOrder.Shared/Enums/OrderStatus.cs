namespace ConfirmOrder.Shared.Enums;

public enum OrderStatus
{
    Pending = 1,
    ConfirmationSent = 2,
    Confirmed = 3,
    AwaitingCancellationReason = 4,
    Cancelled = 5,
    SupportRequested = 6,
    Failed = 7
}
