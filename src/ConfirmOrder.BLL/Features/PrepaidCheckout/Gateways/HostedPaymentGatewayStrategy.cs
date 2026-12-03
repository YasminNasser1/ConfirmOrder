using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Features.PrepaidCheckout.Gateways;

public class HostedPaymentGatewayStrategy : IPaymentGatewayStrategy
{
    private readonly ILogger<HostedPaymentGatewayStrategy> _logger;

    public HostedPaymentGatewayStrategy(ILogger<HostedPaymentGatewayStrategy> logger)
    {
        _logger = logger;
    }

    public string ProviderName => "ConfirmOrder_HostedPay";

    public string GenerateCheckoutUrl(Order order, string baseWebUrl)
        => $"{baseWebUrl.TrimEnd('/')}/Checkout/Pay/{order.Id}";

    public Task<Result<string>> ProcessPaymentAsync(
        Order order,
        PaymentMethodType paymentMethod,
        string? payerReference,
        CancellationToken cancellationToken = default)
    {
        var prefix = paymentMethod switch
        {
            PaymentMethodType.ApplePay => "APAY",
            PaymentMethodType.VisaMastercard => "VISA",
            PaymentMethodType.MobileWallet => "WALLET",
            _ => "PAY"
        };

        var transactionId = $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100000, 999999)}";
        var paidAmount = order.DiscountedTotalAmount ?? order.TotalAmount;

        _logger.LogInformation(
            "Processed online payment via {Provider} ({PaymentMethod}) for Order #{OrderNumber} ({OrderId}): Amount={Amount} {Currency}, TxId={TransactionId}",
            ProviderName,
            paymentMethod,
            order.OrderNumber,
            order.Id,
            paidAmount,
            order.Currency,
            transactionId);

        return Task.FromResult(Result<string>.Success(transactionId));
    }
}
