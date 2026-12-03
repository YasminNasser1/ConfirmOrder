using System.Net.Http.Json;
using System.Text.Json;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.WhatsApp;

/// <summary>
/// Sends real WhatsApp messages through the local Node.js Baileys QR Gateway as a single clean message.
/// </summary>
public class BaileysWhatsAppProvider : IWhatsAppProvider
{
    private const string DefaultGatewayUrl = "http://localhost:3005";

    private readonly HttpClient _httpClient;
    private readonly WhatsAppOptions _options;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILogger<BaileysWhatsAppProvider> _logger;

    public BaileysWhatsAppProvider(
        HttpClient httpClient,
        IOptions<WhatsAppOptions> options,
        ITenantProvider tenantProvider,
        ILogger<BaileysWhatsAppProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _tenantProvider = tenantProvider;
        _logger = logger;
    }

    private string BaseGatewayUrl => string.IsNullOrWhiteSpace(_options.BaileysGatewayUrl)
        ? DefaultGatewayUrl
        : _options.BaileysGatewayUrl.TrimEnd('/');

    private string CurrentTenantKey => _tenantProvider.CurrentTenantId?.ToString() ?? DomainDefaults.DefaultTenantKey;

    public Task<Result<string>> SendInteractiveMessageAsync(
        string recipientPhone,
        WhatsAppConfirmationPayload payload,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        return PostToGatewayAsync(
            new { tenantId = CurrentTenantKey, phone = recipientPhone, text = payload.BodyText },
            recipientPhone,
            cancellationToken);
    }

    public Task<Result<string>> SendTextMessageAsync(
        string recipientPhone,
        string text,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        return PostToGatewayAsync(
            new { tenantId = CurrentTenantKey, phone = recipientPhone, text },
            recipientPhone,
            cancellationToken);
    }

    private async Task<Result<string>> PostToGatewayAsync(
        object body,
        string recipientPhone,
        CancellationToken cancellationToken)
    {
        var baseUrl = BaseGatewayUrl;

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"{baseUrl}/send", body, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Baileys gateway failed ({Status}): {Body}", response.StatusCode, responseBody);
                return Result<string>.Failure($"Baileys gateway error ({(int)response.StatusCode}): {responseBody}", ErrorCodes.BaileysApiError);
            }

            using var doc = JsonDocument.Parse(responseBody);
            var messageId = doc.RootElement.TryGetProperty("messageId", out var idProp)
                ? idProp.GetString() ?? $"baileys_{Guid.NewGuid():N}"
                : $"baileys_{Guid.NewGuid():N}";

            _logger.LogInformation("Sent WhatsApp message via Baileys gateway to {Phone} (id: {MessageId})", recipientPhone, messageId);
            return Result<string>.Success(messageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reach Baileys gateway at {BaseUrl}", baseUrl);
            return Result<string>.Failure($"Baileys gateway unreachable: {ex.Message}", ErrorCodes.BaileysUnreachable);
        }
    }
}
