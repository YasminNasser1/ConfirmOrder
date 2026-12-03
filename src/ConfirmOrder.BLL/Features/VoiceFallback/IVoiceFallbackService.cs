using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Features.VoiceFallback;

namespace ConfirmOrder.BLL.Features.VoiceFallback;

public interface IVoiceFallbackService
{
    Task<Result<VoiceCallLogDto>> ExecuteVoiceFallbackAsync(
        TriggerVoiceFallbackRequest request,
        CancellationToken cancellationToken = default);

    Task<int> ProcessUnreadOrdersFallbackBatchAsync(
        CancellationToken cancellationToken = default);
}
