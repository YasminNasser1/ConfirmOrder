using System.Net.Http.Json;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services.StoreSync;

public class WebhookCallbackStoreSyncStrategy : IPlatformStoreSyncStrategy
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<WebhookCallbackStoreSyncStrategy> _logger;

    public WebhookCallbackStoreSyncStrategy(HttpClient httpClient, ILogger<WebhookCallbackStoreSyncStrategy> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public bool CanHandle(TenantIntegration integration)
        => !string.IsNullOrWhiteSpace(integration.StoreSyncWebhookUrl);

    public async Task<bool> SyncAsync(
        Order order,
        TenantIntegration integration,
        string? note,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                externalOrderId = order.ExternalOrderId,
                orderNumber = order.OrderNumber,
                status = order.Status.ToString(),
                cancellationReason = order.CancellationReason,
                note,
                updatedAt = DateTime.UtcNow
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, integration.StoreSyncWebhookUrl);
            request.Headers.Add("X-Api-Key", integration.ApiKey);
            if (!string.IsNullOrWhiteSpace(integration.StoreApiAccessToken))
            {
                request.Headers.Add("Authorization", $"Bearer {integration.StoreApiAccessToken}");
                request.Headers.Add("api-key", integration.StoreApiAccessToken);
            }
            request.Content = JsonContent.Create(payload);

            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Synced order {OrderNumber} ({Status}) back to store {StoreUrl}.",
                    order.OrderNumber, order.Status, integration.StoreUrl);
                return true;
            }

            _logger.LogWarning("Failed to sync order {OrderNumber} to store {StoreUrl}. StatusCode: {StatusCode}",
                order.OrderNumber, integration.StoreUrl, response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing order {OrderNumber} to store {StoreUrl}.",
                order.OrderNumber, integration.StoreUrl);
            return false;
        }
    }
}
