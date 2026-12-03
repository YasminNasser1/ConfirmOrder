using System.Net.Http.Json;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.WhatsApp;

public class WhatsAppGatewayClient : IWhatsAppGatewayClient
{
    private const string DefaultGatewayUrl = "http://localhost:3005";

    private readonly HttpClient _httpClient;
    private readonly ITenantProvider _tenantProvider;
    private readonly WhatsAppOptions _whatsAppOptions;

    public WhatsAppGatewayClient(
        HttpClient httpClient,
        ITenantProvider tenantProvider,
        IOptions<WhatsAppOptions> whatsAppOptions)
    {
        _httpClient = httpClient;
        _tenantProvider = tenantProvider;
        _whatsAppOptions = whatsAppOptions.Value;
    }

    private string BaseGatewayUrl => string.IsNullOrWhiteSpace(_whatsAppOptions.BaileysGatewayUrl)
        ? DefaultGatewayUrl
        : _whatsAppOptions.BaileysGatewayUrl.TrimEnd('/');

    private string CurrentTenantKey => _tenantProvider.CurrentTenantId?.ToString() ?? DomainDefaults.DefaultTenantKey;

    public async Task<Result<string>> GetSessionStatusJsonAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{BaseGatewayUrl}/status?tenantId={CurrentTenantKey}", cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return Result<string>.Success(content);
        }
        catch (Exception ex)
        {
            return Result<string>.Failure(ex.Message, ErrorCodes.GatewayOffline);
        }
    }

    public async Task<Result<string>> LogoutSessionJsonAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"{BaseGatewayUrl}/logout", new { tenantId = CurrentTenantKey }, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return Result<string>.Success(content);
        }
        catch (Exception ex)
        {
            return Result<string>.Failure(ex.Message, ErrorCodes.GatewayOffline);
        }
    }
}
