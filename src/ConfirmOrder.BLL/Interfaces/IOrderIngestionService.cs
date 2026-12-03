using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Orders;

namespace ConfirmOrder.BLL.Interfaces;

public interface IOrderIngestionService
{
    Task<Result<IngestOrderResultDto>> IngestWebhookAsync(
        WebhookIngestionRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<IngestOrderResultDto>> SimulateOrderForCurrentTenantAsync(
        SimulateOrderRequest request,
        CancellationToken cancellationToken = default);
}
