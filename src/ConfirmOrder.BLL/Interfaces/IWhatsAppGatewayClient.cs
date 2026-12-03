using ConfirmOrder.Shared.Common;

namespace ConfirmOrder.BLL.Interfaces;

public interface IWhatsAppGatewayClient
{
    Task<Result<string>> GetSessionStatusJsonAsync(CancellationToken cancellationToken = default);
    Task<Result<string>> LogoutSessionJsonAsync(CancellationToken cancellationToken = default);
}
