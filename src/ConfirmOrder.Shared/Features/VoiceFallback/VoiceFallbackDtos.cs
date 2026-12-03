using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.Features.VoiceFallback;

public record VoiceCallLogDto(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    string CustomerPhone,
    VoiceFallbackReason Reason,
    VoiceCallStatus Status,
    string? Transcript,
    string? CustomerDecisionNote,
    int DurationSeconds,
    DateTime CreatedAt);

public record TriggerVoiceFallbackRequest(
    [Required] Guid OrderId,
    VoiceFallbackReason Reason = VoiceFallbackReason.ManualTrigger,
    string SimulatedDecision = "CONFIRM",
    string? CancellationReason = null);
