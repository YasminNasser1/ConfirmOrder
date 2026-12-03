using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Features.VoiceFallback;

/// <summary>
/// Background worker that monitors unread/ignored WhatsApp confirmation messages for Pro-bundle tenants
/// and automatically triggers an AI Voice Call after the tenant's configured delay.
/// </summary>
public class UnreadOrdersVoiceFallbackWorker : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UnreadOrdersVoiceFallbackWorker> _logger;

    public UnreadOrdersVoiceFallbackWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<UnreadOrdersVoiceFallbackWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("UnreadOrdersVoiceFallbackWorker started (interval: {Interval}).", CheckInterval);

        using var timer = new PeriodicTimer(CheckInterval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var voiceService = scope.ServiceProvider.GetRequiredService<IVoiceFallbackService>();
                var count = await voiceService.ProcessUnreadOrdersFallbackBatchAsync(stoppingToken);

                if (count > 0)
                {
                    _logger.LogInformation("UnreadOrdersVoiceFallbackWorker processed {Count} unread orders via AI Voice Call.", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in UnreadOrdersVoiceFallbackWorker execution loop.");
            }
        }
    }
}
