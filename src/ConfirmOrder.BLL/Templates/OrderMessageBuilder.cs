using System.Text;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Templates;

public record InteractiveButton(string Id, string Title);

public record WhatsAppConfirmationPayload(
    string BodyText,
    IReadOnlyList<InteractiveButton> Buttons);

public static class OrderMessageBuilder
{
    public static WhatsAppConfirmationPayload BuildConfirmationMessage(Order order, string brandName)
    {
        var itemsSummary = new StringBuilder();
        foreach (var item in order.Items)
        {
            var variantPart = string.IsNullOrWhiteSpace(item.Variant) ? string.Empty : $" - {item.Variant}";
            var qtyPart = item.Quantity > 1 ? $" (x{item.Quantity})" : string.Empty;
            itemsSummary.AppendLine($"{item.ProductName}{variantPart}{qtyPart}");
        }

        var body = $"""
            أهلاً أ/ {order.CustomerName} 👋
            حضرتك طلبت من براند {brandName} :

            {itemsSummary.ToString().TrimEnd()}

            إجمالي الطلب: {order.TotalAmount:0.00} {order.Currency}
            رقم الطلب: {order.OrderNumber}

            من فضلك أكد علشان نرتب التوصيل:

            ✅ لو حابب تستلم اضغط "تأكيد"
            ❌ لو مش عايز الطلب اضغط "إلغاء"
            📞 للتواصل مع الدعم اضغط "طلب الدعم"

            شكراً لثقتك في {brandName} 🙏
            """;

        var buttons = new List<InteractiveButton>
        {
            new(WhatsAppButtonIds.ConfirmOrder, "تأكيد الأوردر"),
            new(WhatsAppButtonIds.CancelOrder, "إلغاء الأوردر"),
            new(WhatsAppButtonIds.RequestSupport, "طلب الدعم")
        };

        return new WhatsAppConfirmationPayload(body, buttons);
    }

    public static string BuildCancellationReasonPrompt(string orderNumber)
        => $"تم تسجيل طلب إلغاء الأوردر رقم {orderNumber}.\nممكن تكتبلنا سبب الإلغاء علشان نقدر نحسن خدمتنا؟";

    public static string BuildCancellationRecordedReply(string orderNumber)
        => $"تم إلغاء الأوردر رقم {orderNumber} وتسجيل ملاحظتك. شكراً لتواصلك معانا 🙏";

    public static string BuildOrderConfirmedReply(string orderNumber, string brandName)
        => "تم تأكيد طلبك بنجاح وسيتم ترتيب الشحن ✅";

    public static string BuildSupportRequestedReply(string orderNumber)
        => $"تم استلام طلب الدعم للأوردر رقم {orderNumber}، وهيتواصل معاك فريق خدمة العملاء في أقرب وقت 📞";

    public static string BuildPrepaidDiscountOfferMessage(
        string orderNumber,
        string brandName,
        decimal originalAmount,
        decimal discountPercent,
        decimal discountedAmount,
        string currency,
        string checkoutUrl)
    {
        return $"""
            🎁 عرض فوري لفترة محدودة من {brandName}!
            وفر {discountPercent:0.#}% على طلبك رقم #{orderNumber} وادفع دلوقتي بأمان قبل الشحن عبر Apple Pay أو فيزا أو المحفظة الإلكترونية 💳

            • المبلغ قبل الخصم: {originalAmount:0.00} {currency}
            • المبلغ بعد خصم {discountPercent:0.#}%: {discountedAmount:0.00} {currency} فقط!

            👇 اضغط Pay Now للدفع الآمن الفوري:
            {checkoutUrl}
            """;
    }

    public static string BuildPrepaidPaymentReceiptMessage(
        string orderNumber,
        string brandName,
        decimal paidAmount,
        string currency,
        PaymentMethodType paymentMethod,
        string transactionId)
    {
        var methodDisplay = paymentMethod switch
        {
            PaymentMethodType.ApplePay => "Apple Pay",
            PaymentMethodType.VisaMastercard => "بطاقة فيزا / ماستركارد",
            PaymentMethodType.MobileWallet => "المحفظة الإلكترونية",
            _ => paymentMethod.ToString()
        };

        return $"""
            ✅ تم استلام دفعتك بنجاح لطلبك رقم #{orderNumber} من {brandName}!
            • المبلغ المدفوع: {paidAmount:0.00} {currency}
            • وسيلة الدفع: {methodDisplay}
            • رقم العملية: {transactionId}

            طلبك مدفوع بالكامل وجاهز للشحن السريع 🚚🙏
            """;
    }
}
