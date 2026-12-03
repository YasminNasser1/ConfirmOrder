using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.BLL.Features.PrepaidCheckout.Gateways;

/// <summary>
/// Strategy interface for generating checkout links and processing online payments (OCP & DIP).
/// </summary>
public interface IPaymentGatewayStrategy
{
    string ProviderName { get; }

    string GenerateCheckoutUrl(Order order, string baseWebUrl);

    Task<Result<string>> ProcessPaymentAsync(
        Order order,
        PaymentMethodType paymentMethod,
        string? payerReference,
        CancellationToken cancellationToken = default);
}
