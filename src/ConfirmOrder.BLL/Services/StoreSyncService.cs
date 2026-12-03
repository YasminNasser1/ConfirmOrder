using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services;

public class StoreSyncService : IStoreSyncService
{
    private readonly IEnumerable<IPlatformStoreSyncStrategy> _strategies;
    private readonly ILogger<StoreSyncService> _logger;

    public StoreSyncService(
        IEnumerable<IPlatformStoreSyncStrategy> strategies,
        ILogger<StoreSyncService> logger)
    {
        _strategies = strategies;
        _logger = logger;
    }

    public async Task<bool> SyncOrderUpdateAsync(
        Order order,
        TenantIntegration integration,
        string? note,
        CancellationToken cancellationToken = default)
    {
        var applicableStrategies = _strategies.Where(s => s.CanHandle(integration)).ToList();
        if (applicableStrategies.Count == 0)
        {
            _logger.LogInformation(
                "No store sync strategy configured for integration {IntegrationId}; order {OrderNumber} status {Status} recorded locally.",
                integration.Id, order.OrderNumber, order.Status);
            return false;
        }

        var anySucceeded = false;
        foreach (var strategy in applicableStrategies)
        {
            if (await strategy.SyncAsync(order, integration, note, cancellationToken))
                anySucceeded = true;
        }

        return anySucceeded;
    }
}
