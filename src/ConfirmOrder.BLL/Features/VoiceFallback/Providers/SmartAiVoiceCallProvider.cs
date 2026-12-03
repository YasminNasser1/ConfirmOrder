using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Features.VoiceFallback.Providers;

public class SmartAiVoiceCallProvider : IAiVoiceCallProvider
{
    private readonly ILogger<SmartAiVoiceCallProvider> _logger;

    public SmartAiVoiceCallProvider(ILogger<SmartAiVoiceCallProvider> logger)
    {
        _logger = logger;
    }

    public Task<Result<AiVoiceCallExecutionResult>> PlaceOrderConfirmationCallAsync(
        Order order,
        string brandName,
        VoiceFallbackReason reason,
        string simulatedDecision = "CONFIRM",
        string? cancellationReason = null,
        CancellationToken cancellationToken = default)
    {
        var callId = $"vapi_ai_{Guid.NewGuid():N}";
        var isConfirmed = !string.Equals(simulatedDecision, "CANCEL", StringComparison.OrdinalIgnoreCase);
        var itemsSummary = string.Join("، ", order.Items.Select(i => i.ProductName));
        if (string.IsNullOrWhiteSpace(itemsSummary))
            itemsSummary = "المنتجات المطلوبة";

        string transcript;
        string? decisionNote;

        if (isConfirmed)
        {
            decisionNote = "أكد العميل الطلب صوتياً أثناء مكالمة الذكاء الاصطناعي";
            transcript = $"""
                🤖 المساعد الصوتي (ConfirmOrder AI): أهلاً بحضرتك أ/ {order.CustomerName}، بكلمك من براند {brandName} بخصوص تأكيد الأوردر رقم #{order.OrderNumber} ({itemsSummary}) بإجمالي {order.TotalAmount:0.00} {order.Currency}. هل نأكد الطلب ونرتب الشحن؟
                👤 العميل ({order.CustomerName}): أيوة تمام، أكد الأوردر واشحنوه على العنوان.
                🤖 المساعد الصوتي (ConfirmOrder AI): تمام يا فندم، تم تأكيد طلبك بنجاح وهيتم تجهيزه للشحن في أقرب وقت. شكراً لثقتك في {brandName}!
                """;
        }
        else
        {
            decisionNote = string.IsNullOrWhiteSpace(cancellationReason)
                ? "طلب العميل إلغاء الأوردر أثناء المكالمة الصوتية"
                : cancellationReason.Trim();

            transcript = $"""
                🤖 المساعد الصوتي (ConfirmOrder AI): أهلاً بحضرتك أ/ {order.CustomerName}، بكلمك من براند {brandName} بخصوص تأكيد الأوردر رقم #{order.OrderNumber} ({itemsSummary}) بإجمالي {order.TotalAmount:0.00} {order.Currency}. هل نأكد الطلب؟
                👤 العميل ({order.CustomerName}): لا للأسف عايز ألغي الطلب ({decisionNote}).
                🤖 المساعد الصوتي (ConfirmOrder AI): ولا يهمك يا فندم، تم إلغاء الطلب وتسجيل ملاحظتك. نتشرف بخدمتك دايماً في {brandName}.
                """;
        }

        _logger.LogInformation(
            "[AI VOICE CALL] Completed automated AI voice call {CallId} to {Phone} for Order #{OrderNumber} (Reason: {Reason}) -> Decision: {Decision}",
            callId,
            order.CustomerPhone,
            order.OrderNumber,
            reason,
            isConfirmed ? "CONFIRMED" : "CANCELLED");

        return Task.FromResult(Result<AiVoiceCallExecutionResult>.Success(new AiVoiceCallExecutionResult(
            ExternalCallId: callId,
            IsConfirmed: isConfirmed,
            Transcript: transcript,
            CustomerDecisionNote: decisionNote,
            DurationSeconds: 38)));
    }
}
