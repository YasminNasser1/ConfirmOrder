using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Features.VoiceFallback.Providers;

public record AiVoiceCallExecutionResult(
    string ExternalCallId,
    bool IsConfirmed,
    string Transcript,
    string? CustomerDecisionNote,
    int DurationSeconds);

/// <summary>
/// Strategy interface for AI Voice Call providers (OCP & DIP).
/// </summary>
public interface IAiVoiceCallProvider
{
    Task<Result<AiVoiceCallExecutionResult>> PlaceOrderConfirmationCallAsync(
        Order order,
        string brandName,
        VoiceFallbackReason reason,
        string simulatedDecision = "CONFIRM",
        string? cancellationReason = null,
        CancellationToken cancellationToken = default);
}
