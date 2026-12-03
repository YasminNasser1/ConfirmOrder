using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class Order : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid TenantIntegrationId { get; set; }
    public string ExternalOrderId { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public PlatformType PlatformType { get; set; }

    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = DomainDefaults.DefaultCurrency;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string? CancellationReason { get; set; }
    public string? CustomerNotes { get; set; }

    public bool IsSyncedToStore { get; set; }
    public DateTime? SyncedToStoreAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? SupportRequestedAt { get; set; }

    // Feature 2: Prepaid 5% Discount Upsell ("تقبض فلوسك قبل الشحن")
    public OrderPaymentStatus PaymentStatus { get; set; } = OrderPaymentStatus.CashOnDelivery;
    public decimal? PrepaidDiscountPercent { get; set; }
    public decimal? DiscountedTotalAmount { get; set; }
    public string? PaymentCheckoutUrl { get; set; }
    public PaymentMethodType? PaidWithMethod { get; set; }
    public string? PaymentTransactionId { get; set; }
    public DateTime? PaidAt { get; set; }

    // Feature 3: AI Voice Call Fallback ("مفيش طلب يضيع - #ivr-fallback")
    public VoiceCallStatus VoiceCallStatus { get; set; } = VoiceCallStatus.NotRequired;
    public VoiceFallbackReason VoiceFallbackReason { get; set; } = VoiceFallbackReason.None;
    public DateTime? VoiceCallAttemptedAt { get; set; }

    public string RawPayload { get; set; } = string.Empty;

    public Tenant Tenant { get; set; } = null!;
    public TenantIntegration TenantIntegration { get; set; } = null!;
    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<OrderStatusHistory> StatusHistories { get; set; } = [];
    public ICollection<MessageLog> MessageLogs { get; set; } = [];
    public ICollection<VoiceCallLog> VoiceCallLogs { get; set; } = [];

    public OrderStatusHistory Confirm(string changedBy = "Customer_WhatsApp", string? note = null)
    {
        var previous = Status;
        Status = OrderStatus.Confirmed;
        ConfirmedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
        return CreateHistory(previous, Status, changedBy, note ?? "تم تأكيد الأوردر من العميل عبر الواتساب");
    }

    public OrderStatusHistory Cancel(string? reason = null, string changedBy = "Customer_WhatsApp", string? note = null)
    {
        var previous = Status;
        Status = OrderStatus.Cancelled;
        CancelledAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason))
            CancellationReason = reason.Trim();

        UpdatedAt = DateTime.UtcNow;
        var effectiveNote = note ?? (reason is not null
            ? $"سبب الإلغاء: {reason}"
            : "تم إلغاء الأوردر من العميل عبر الواتساب");

        return CreateHistory(previous, Status, changedBy, effectiveNote);
    }

    public OrderStatusHistory RequestSupport(string changedBy = "Customer_WhatsApp", string? note = null)
    {
        var previous = Status;
        Status = OrderStatus.SupportRequested;
        SupportRequestedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
        return CreateHistory(previous, Status, changedBy, note ?? "العميل طلب التواصل مع الدعم عبر الواتساب");
    }

    public OrderStatusHistory MarkConfirmationSent(string changedBy = "System")
    {
        var previous = Status;
        Status = OrderStatus.ConfirmationSent;
        UpdatedAt = DateTime.UtcNow;
        return CreateHistory(previous, Status, changedBy, "WhatsApp confirmation message sent");
    }

    public OrderStatusHistory MarkConfirmationDeliveryFailed(string? error, string changedBy = "System")
    {
        var previous = Status;
        Status = OrderStatus.Pending;
        UpdatedAt = DateTime.UtcNow;
        return CreateHistory(previous, Status, changedBy, $"بانتظار المراجعة (تعذر إرسال رسالة الواتساب: {error})");
    }

    public decimal AttachPrepaidOffer(decimal discountPercent, string checkoutUrl)
    {
        var clampedDiscount = Math.Clamp(discountPercent, 1m, 50m);
        var discountValue = Math.Round(TotalAmount * (clampedDiscount / 100m), 2);
        var finalPayable = Math.Max(1m, TotalAmount - discountValue);

        PrepaidDiscountPercent = clampedDiscount;
        DiscountedTotalAmount = finalPayable;
        PaymentCheckoutUrl = checkoutUrl;
        PaymentStatus = OrderPaymentStatus.PrepaidOfferSent;
        UpdatedAt = DateTime.UtcNow;

        return finalPayable;
    }

    public OrderStatusHistory MarkAsPaidOnline(PaymentMethodType paymentMethod, string transactionId)
    {
        var previous = Status;
        PaymentStatus = OrderPaymentStatus.PaidOnline;
        PaidWithMethod = paymentMethod;
        PaymentTransactionId = transactionId;
        PaidAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;

        var methodName = paymentMethod switch
        {
            PaymentMethodType.ApplePay => "Apple Pay",
            PaymentMethodType.VisaMastercard => "بطاقة بنكية (Visa / Mastercard)",
            PaymentMethodType.MobileWallet => "المحفظة الإلكترونية",
            _ => paymentMethod.ToString()
        };

        var paidAmount = DiscountedTotalAmount ?? TotalAmount;
        return CreateHistory(
            previous,
            Status,
            "PrepaidCheckout",
            $"تم دفع الطلب أونلاين قبل الشحن بمبلغ {paidAmount:0.00} {Currency} عبر {methodName} (رقم العملية: {transactionId})");
    }

    public OrderStatusHistory ApplyVoiceCallOutcome(
        VoiceFallbackReason reason,
        bool isConfirmed,
        string? customerNote = null)
    {
        VoiceFallbackReason = reason;
        VoiceCallAttemptedAt = DateTime.UtcNow;

        if (isConfirmed)
        {
            VoiceCallStatus = VoiceCallStatus.ConfirmedByVoice;
            return Confirm(
                changedBy: "AI_Voice_Call",
                note: customerNote ?? "تم تأكيد الطلب تلقائياً عبر مكالمة الذكاء الاصطناعي الصوتية 📞");
        }

        VoiceCallStatus = VoiceCallStatus.CancelledByVoice;
        return Cancel(
            reason: customerNote ?? "طلب العميل الإلغاء أثناء المكالمة الصوتية",
            changedBy: "AI_Voice_Call",
            note: $"تم إلغاء الطلب عبر مكالمة الذكاء الاصطناعي الصوتية ({customerNote ?? "بدون سبب محدد"})");
    }

    public void MarkSyncedToStore()
    {
        IsSyncedToStore = true;
        SyncedToStoreAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public OrderStatusHistory CreateHistory(OrderStatus fromStatus, OrderStatus toStatus, string changedBy, string? note = null)
    {
        return new OrderStatusHistory
        {
            TenantId = TenantId,
            OrderId = Id,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedBy = changedBy,
            Note = note
        };
    }
}
