using ConfirmOrder.BLL.Templates;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.WhatsApp;

/// <summary>
/// Routes to MetaWhatsAppProvider whenever tenant credentials exist or Provider == "Meta",
/// BaileysWhatsAppProvider when Provider == "Baileys",
/// otherwise falls back to MockWhatsAppProvider for local testing.
/// </summary>
public class SmartWhatsAppProvider : IWhatsAppProvider
{
    private readonly MetaWhatsAppProvider _metaProvider;
    private readonly BaileysWhatsAppProvider _baileysProvider;
    private readonly MockWhatsAppProvider _mockProvider;
    private readonly WhatsAppOptions _options;

    public SmartWhatsAppProvider(
        MetaWhatsAppProvider metaProvider,
        BaileysWhatsAppProvider baileysProvider,
        MockWhatsAppProvider mockProvider,
        IOptions<WhatsAppOptions> options)
    {
        _metaProvider = metaProvider;
        _baileysProvider = baileysProvider;
        _mockProvider = mockProvider;
        _options = options.Value;
    }

    public async Task<Result<string>> SendInteractiveMessageAsync(
        string recipientPhone,
        WhatsAppConfirmationPayload payload,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var provider = ResolveProvider(phoneNumberId, accessToken);
        var result = await provider.SendInteractiveMessageAsync(recipientPhone, payload, phoneNumberId, accessToken, cancellationToken);
        if (!result.IsSuccess && provider == _baileysProvider)
        {
            return await _mockProvider.SendInteractiveMessageAsync(recipientPhone, payload, phoneNumberId, accessToken, cancellationToken);
        }
        return result;
    }

    public async Task<Result<string>> SendTextMessageAsync(
        string recipientPhone,
        string text,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var provider = ResolveProvider(phoneNumberId, accessToken);
        var result = await provider.SendTextMessageAsync(recipientPhone, text, phoneNumberId, accessToken, cancellationToken);
        if (!result.IsSuccess && provider == _baileysProvider)
        {
            return await _mockProvider.SendTextMessageAsync(recipientPhone, text, phoneNumberId, accessToken, cancellationToken);
        }
        return result;
    }

    private IWhatsAppProvider ResolveProvider(string? tenantPhoneNumberId, string? tenantAccessToken)
    {
        var hasTenantCredentials = !string.IsNullOrWhiteSpace(tenantPhoneNumberId)
                                && !string.IsNullOrWhiteSpace(tenantAccessToken);

        if (hasTenantCredentials || string.Equals(_options.Provider, "Meta", StringComparison.OrdinalIgnoreCase))
            return _metaProvider;

        if (string.Equals(_options.Provider, "Baileys", StringComparison.OrdinalIgnoreCase))
            return _baileysProvider;

        return _mockProvider;
    }
}
