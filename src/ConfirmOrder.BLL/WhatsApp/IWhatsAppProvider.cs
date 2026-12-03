using ConfirmOrder.BLL.Templates;
using ConfirmOrder.Shared.Common;

namespace ConfirmOrder.BLL.WhatsApp;

public interface IWhatsAppProvider
{
    Task<Result<string>> SendInteractiveMessageAsync(
        string recipientPhone,
        WhatsAppConfirmationPayload payload,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default);

    Task<Result<string>> SendTextMessageAsync(
        string recipientPhone,
        string text,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default);
}
