using ConfirmOrder.BLL.Templates;
using ConfirmOrder.Shared.Common;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.WhatsApp;

public class MockWhatsAppProvider : IWhatsAppProvider
{
    private readonly ILogger<MockWhatsAppProvider> _logger;

    public MockWhatsAppProvider(ILogger<MockWhatsAppProvider> logger)
    {
        _logger = logger;
    }

    public Task<Result<string>> SendInteractiveMessageAsync(
        string recipientPhone,
        WhatsAppConfirmationPayload payload,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var buttonsDisplay = string.Join(" | ", payload.Buttons.Select(b => $"[{b.Id}: {b.Title}]"));
        _logger.LogInformation(
            "[MOCK WHATSAPP] To: {Phone}\n{Body}\nButtons: {Buttons}",
            recipientPhone, payload.BodyText, buttonsDisplay);

        return Task.FromResult(Result<string>.Success($"wamid.mock.{Guid.NewGuid():N}"));
    }

    public Task<Result<string>> SendTextMessageAsync(
        string recipientPhone,
        string text,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("[MOCK WHATSAPP] To: {Phone}\n{Body}", recipientPhone, text);
        return Task.FromResult(Result<string>.Success($"wamid.mock.{Guid.NewGuid():N}"));
    }
}
