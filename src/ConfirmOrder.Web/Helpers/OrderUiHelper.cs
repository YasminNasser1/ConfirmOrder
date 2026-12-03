using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Web.Helpers;

public readonly record struct OrderStatusDisplayInfo(
    string BadgeClass,
    string IconClass,
    string Label,
    string RowClass,
    string HeroClass,
    string HeroTitle,
    string HeroDescription);

public static class OrderUiHelper
{
    public static OrderStatusDisplayInfo GetStatusDisplay(OrderStatus status, string? cancellationReason = null) => status switch
    {
        OrderStatus.Confirmed => new(
            BadgeClass: "co-status-confirmed",
            IconClass: "bi-check-circle-fill",
            Label: "مؤكد",
            RowClass: "co-row-confirmed",
            HeroClass: "confirmed",
            HeroTitle: "✅ تم تأكيد هذا الطلب بنجاح",
            HeroDescription: "أكد العميل الطلب وهو جاهز الآن للتجهيز والشحن."),

        OrderStatus.Cancelled or OrderStatus.AwaitingCancellationReason => new(
            BadgeClass: "co-status-cancelled",
            IconClass: "bi-x-circle-fill",
            Label: "ملغي",
            RowClass: "co-row-cancelled",
            HeroClass: "cancelled",
            HeroTitle: "❌ هذا الطلب ملغي",
            HeroDescription: !string.IsNullOrWhiteSpace(cancellationReason)
                ? $"سبب الإلغاء من العميل: {cancellationReason}"
                : "قام العميل بإلغاء الطلب."),

        OrderStatus.SupportRequested => new(
            BadgeClass: "co-status-support",
            IconClass: "bi-headset",
            Label: "طلب دعم",
            RowClass: "co-row-support",
            HeroClass: "support",
            HeroTitle: "📞 العميل يطلب التواصل مع خدمة العملاء (طلب دعم)",
            HeroDescription: "يرجى التواصل مع العميل على رقم الواتساب للرد على استفساره أو تعديل الطلب."),

        _ => new(
            BadgeClass: "co-status-waiting",
            IconClass: "bi-hourglass-split",
            Label: "تحت المراجعة",
            RowClass: "co-row-waiting",
            HeroClass: "waiting",
            HeroTitle: "⏳ الطلب تحت المراجعة (لم يتم الرد من العميل بعد)",
            HeroDescription: "في انتظار رد العميل على رسالة تأكيد الواتساب (أو التحويل التلقائي لمكالمة AI في باقة Pro).")
    };

    public static (string BadgeClass, string IconClass, string Label) GetPaymentStatusDisplay(OrderPaymentStatus paymentStatus) => paymentStatus switch
    {
        OrderPaymentStatus.PaidOnline => ("co-badge-emerald", "bi-credit-card-2-front-fill", "مدفوع قبل الشحن"),
        OrderPaymentStatus.PrepaidOfferSent => ("co-badge-blue", "bi-gift-fill", "أُرسل عرض خصم 5%"),
        OrderPaymentStatus.PaymentFailed => ("co-badge-rose", "bi-exclamation-circle-fill", "فشل الدفع"),
        _ => ("co-badge-slate", "bi-cash-coin", "عند الاستلام (COD)")
    };

    public static (string BadgeClass, string IconClass, string Label) GetBundleDisplay(BundleTier tier) => tier switch
    {
        BundleTier.ProAiVoice => ("co-badge-emerald", "bi-robot", "باقة Pro (واتساب + دفع + مكالمات AI)"),
        BundleTier.GrowthPrepaid => ("co-badge-blue", "bi-credit-card-fill", "باقة Growth (واتساب + الدفع قبل الشحن)"),
        _ => ("co-badge-slate", "bi-whatsapp", "الباقة الأساسية (Starter - تأكيد واتساب)")
    };

    public static string GetVoiceFallbackReasonLabel(VoiceFallbackReason reason) => reason switch
    {
        VoiceFallbackReason.NoWhatsAppOnNumber => "الرقم ليس عليه واتساب (تحويل تلقائي)",
        VoiceFallbackReason.MessageUnreadOrIgnored => "الرسالة لم تُقرأ / تجاهل العميل الرد",
        VoiceFallbackReason.ManualTrigger => "اتصال AI فوري من لوحة التحكم",
        _ => "متابعة صوتية"
    };

    public static string GetFilterTitle(OrderStatus? status) => status switch
    {
        OrderStatus.Confirmed => "الأوردرات المؤكدة",
        OrderStatus.Cancelled => "الأوردرات الملغاة",
        OrderStatus.SupportRequested => "طلبات الدعم",
        OrderStatus.Pending or OrderStatus.ConfirmationSent => "أوردرات تحت المراجعة",
        _ => "أحدث الأوردرات المستلمة"
    };

    public static string GetAvatarInitial(string? name, string fallback = "ع")
        => !string.IsNullOrWhiteSpace(name) ? name.Trim()[0].ToString().ToUpperInvariant() : fallback;
}
