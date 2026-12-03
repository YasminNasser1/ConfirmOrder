using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class VoiceCallLog : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public string CustomerPhone { get; set; } = string.Empty;
    public VoiceFallbackReason Reason { get; set; }
    public VoiceCallStatus Status { get; set; }
    public string? ExternalCallId { get; set; }
    public string? Transcript { get; set; }
    public string? CustomerDecisionNote { get; set; }
    public int DurationSeconds { get; set; }

    public Order Order { get; set; } = null!;

    public static VoiceCallLog Create(
        Guid tenantId,
        Guid orderId,
        string customerPhone,
        VoiceFallbackReason reason,
        VoiceCallStatus status,
        string transcript,
        string? customerDecisionNote,
        int durationSeconds = 35,
        string? externalCallId = null)
    {
        return new VoiceCallLog
        {
            TenantId = tenantId,
            OrderId = orderId,
            CustomerPhone = customerPhone,
            Reason = reason,
            Status = status,
            ExternalCallId = externalCallId ?? $"ai_call_{Guid.NewGuid():N}",
            Transcript = transcript,
            CustomerDecisionNote = customerDecisionNote,
            DurationSeconds = durationSeconds
        };
    }
}
