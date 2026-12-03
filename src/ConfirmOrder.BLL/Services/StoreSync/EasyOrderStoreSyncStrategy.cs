using System.Net.Http.Json;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Enums;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services.StoreSync;

public class EasyOrderStoreSyncStrategy : IPlatformStoreSyncStrategy
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<EasyOrderStoreSyncStrategy> _logger;

    public EasyOrderStoreSyncStrategy(HttpClient httpClient, ILogger<EasyOrderStoreSyncStrategy> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public bool CanHandle(TenantIntegration integration)
        => integration.PlatformType == PlatformType.EasyOrder
           && !string.IsNullOrWhiteSpace(integration.StoreApiAccessToken);

    public async Task<bool> SyncAsync(
        Order order,
        TenantIntegration integration,
        string? note,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(order.ExternalOrderId))
            return false;

        var easyOrderStatus = order.Status switch
        {
            OrderStatus.Confirmed => "confirmed",
            OrderStatus.Cancelled or OrderStatus.AwaitingCancellationReason => "canceled",
            OrderStatus.SupportRequested => "pending",
            _ => null
        };

        if (easyOrderStatus is null)
            return false;

        try
        {
            var endpoint = $"https://api.easy-orders.net/api/v1/external-apps/orders/{Uri.EscapeDataString(order.ExternalOrderId)}";
            using var request = new HttpRequestMessage(HttpMethod.Patch, endpoint);
            request.Headers.Add("api-key", integration.StoreApiAccessToken!.Trim());
            request.Content = JsonContent.Create(new { status = easyOrderStatus });

            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Synced order {OrderNumber} status '{EasyStatus}' directly to EasyOrder API.",
                    order.OrderNumber, easyOrderStatus);
                return true;
            }

            _logger.LogWarning("EasyOrder API status sync returned {StatusCode} for order {OrderNumber}.",
                response.StatusCode, order.OrderNumber);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling EasyOrder API for order {OrderNumber}.", order.OrderNumber);
            return false;
        }
    }
}
