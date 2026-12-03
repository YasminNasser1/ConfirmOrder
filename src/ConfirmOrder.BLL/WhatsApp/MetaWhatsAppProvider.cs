using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.WhatsApp;

public class MetaWhatsAppProvider : IWhatsAppProvider
{
    private readonly HttpClient _httpClient;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<MetaWhatsAppProvider> _logger;

    public MetaWhatsAppProvider(
        HttpClient httpClient,
        IOptions<WhatsAppOptions> options,
        ILogger<MetaWhatsAppProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public Task<Result<string>> SendInteractiveMessageAsync(
        string recipientPhone,
        WhatsAppConfirmationPayload payload,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = recipientPhone.TrimStart('+'),
            type = "interactive",
            interactive = new
            {
                type = "button",
                body = new { text = payload.BodyText },
                action = new
                {
                    buttons = payload.Buttons.Select(b => new
                    {
                        type = "reply",
                        reply = new { id = b.Id, title = b.Title }
                    }).ToArray()
                }
            }
        };

        return SendRequestAsync(requestBody, phoneNumberId, accessToken, cancellationToken);
    }

    public Task<Result<string>> SendTextMessageAsync(
        string recipientPhone,
        string text,
        string? phoneNumberId,
        string? accessToken,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = recipientPhone.TrimStart('+'),
            type = "text",
            text = new { body = text }
        };

        return SendRequestAsync(requestBody, phoneNumberId, accessToken, cancellationToken);
    }

    private async Task<Result<string>> SendRequestAsync(
        object body,
        string? tenantPhoneNumberId,
        string? tenantAccessToken,
        CancellationToken cancellationToken)
    {
        var phoneNumberId = string.IsNullOrWhiteSpace(tenantPhoneNumberId)
            ? _options.DefaultPhoneNumberId
            : tenantPhoneNumberId;
        var accessToken = string.IsNullOrWhiteSpace(tenantAccessToken)
            ? _options.DefaultAccessToken
            : tenantAccessToken;

        if (string.IsNullOrWhiteSpace(phoneNumberId) || string.IsNullOrWhiteSpace(accessToken))
            return Result<string>.Failure("WhatsApp PhoneNumberId or AccessToken is not configured.", ErrorCodes.WhatsAppNotConfigured);

        var url = $"https://graph.facebook.com/{_options.GraphApiVersion}/{phoneNumberId}/messages";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(body);

        var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Meta WhatsApp API error ({StatusCode}): {Response}", response.StatusCode, responseText);
            return Result<string>.Failure($"Meta API returned {(int)response.StatusCode}", ErrorCodes.MetaApiError);
        }

        using var doc = JsonDocument.Parse(responseText);
        var messageId = doc.RootElement
            .GetProperty("messages")[0]
            .GetProperty("id")
            .GetString() ?? string.Empty;

        return Result<string>.Success(messageId);
    }
}
