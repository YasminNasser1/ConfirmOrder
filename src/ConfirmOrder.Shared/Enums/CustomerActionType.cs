namespace ConfirmOrder.Shared.Enums;

public enum CustomerActionType
{
    ConfirmOrder = 1,
    CancelOrder = 2,
    RequestSupport = 3,
    CancellationReasonReply = 4,
    PrepaidPaymentCompleted = 5,
    AiVoiceCallConfirmed = 6,
    AiVoiceCallCancelled = 7
}
