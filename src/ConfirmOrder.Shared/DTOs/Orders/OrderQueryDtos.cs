using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Features.VoiceFallback;

namespace ConfirmOrder.Shared.DTOs.Orders;

public record DashboardStatsDto(
    int TotalOrders,
    int ConfirmedOrders,
    int CancelledOrders,
    int SupportRequestedOrders,
    int PendingOrders,
    double ConfirmationRatePercent,
    int UsedMessagesThisMonth,
    int MonthlyMessageQuota,
    int PaidOnlineOrders = 0,
    int VoiceFallbackConfirmedOrders = 0,
    BundleTier CurrentBundle = BundleTier.StarterConfirmation);

public record OrderListItemDto(
    Guid Id,
    string OrderNumber,
    PlatformType PlatformType,
    string CustomerName,
    string CustomerPhone,
    decimal TotalAmount,
    string Currency,
    OrderStatus Status,
    string? CancellationReason,
    bool IsSyncedToStore,
    DateTime CreatedAt,
    OrderPaymentStatus PaymentStatus = OrderPaymentStatus.CashOnDelivery,
    VoiceCallStatus VoiceCallStatus = VoiceCallStatus.NotRequired);

public record OrderHistoryItemDto(
    OrderStatus FromStatus,
    OrderStatus ToStatus,
    string? Note,
    string ChangedBy,
    DateTime CreatedAt);

public record OrderMessageLogDto(
    MessageDirection Direction,
    string Content,
    CustomerActionType? InteractiveAction,
    MessageStatus Status,
    DateTime CreatedAt);

public record OrderDetailsDto(
    Guid Id,
    string OrderNumber,
    string ExternalOrderId,
    PlatformType PlatformType,
    string CustomerName,
    string CustomerPhone,
    decimal TotalAmount,
    string Currency,
    OrderStatus Status,
    string? CancellationReason,
    string? CustomerNotes,
    bool IsSyncedToStore,
    DateTime? SyncedToStoreAt,
    DateTime CreatedAt,
    IReadOnlyList<ParsedOrderItemDto> Items,
    IReadOnlyList<OrderHistoryItemDto> Histories,
    IReadOnlyList<OrderMessageLogDto> MessageLogs,
    OrderPaymentStatus PaymentStatus = OrderPaymentStatus.CashOnDelivery,
    decimal? PrepaidDiscountPercent = null,
    decimal? DiscountedTotalAmount = null,
    string? PaymentCheckoutUrl = null,
    PaymentMethodType? PaidWithMethod = null,
    string? PaymentTransactionId = null,
    DateTime? PaidAt = null,
    VoiceCallStatus VoiceCallStatus = VoiceCallStatus.NotRequired,
    VoiceFallbackReason VoiceFallbackReason = VoiceFallbackReason.None,
    DateTime? VoiceCallAttemptedAt = null,
    IReadOnlyList<VoiceCallLogDto>? VoiceCallLogs = null);
