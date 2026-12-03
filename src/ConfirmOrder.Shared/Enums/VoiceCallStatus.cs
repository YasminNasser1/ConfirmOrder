namespace ConfirmOrder.Shared.Enums;

public enum VoiceCallStatus
{
    NotRequired = 0,
    Scheduled = 1,
    InProgress = 2,
    ConfirmedByVoice = 3,
    CancelledByVoice = 4,
    NoAnswer = 5,
    Failed = 6
}

public enum VoiceFallbackReason
{
    None = 0,
    NoWhatsAppOnNumber = 1,
    MessageUnreadOrIgnored = 2,
    ManualTrigger = 3
}
