using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Features.PrepaidCheckout;

namespace ConfirmOrder.BLL.Features.PrepaidCheckout;

public interface IPrepaidOfferService
{
    Task<Result> TrySendPrepaidOfferAfterConfirmationAsync(
        Order order,
        CancellationToken cancellationToken = default);

    Task<Result<PrepaidCheckoutOrderDto>> GetCheckoutOrderDetailsAsync(
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<Result<PrepaidPaymentResultDto>> CompletePaymentAsync(
        ProcessPrepaidPaymentRequest request,
        CancellationToken cancellationToken = default);
}
