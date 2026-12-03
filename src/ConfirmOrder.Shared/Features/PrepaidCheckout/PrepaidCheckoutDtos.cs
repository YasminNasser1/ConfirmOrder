using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.Features.PrepaidCheckout;

public record PrepaidCheckoutOrderDto(
    Guid OrderId,
    string OrderNumber,
    string BrandName,
    string CustomerName,
    string CustomerPhone,
    decimal OriginalAmount,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal FinalPayableAmount,
    string Currency,
    OrderPaymentStatus PaymentStatus,
    PaymentMethodType? PaidWithMethod,
    string? PaymentTransactionId,
    DateTime? PaidAt,
    IReadOnlyList<ParsedOrderItemDto> Items);

public record ProcessPrepaidPaymentRequest(
    [Required] Guid OrderId,
    [Required] PaymentMethodType PaymentMethod,
    string? PayerReference = null);

public record PrepaidPaymentResultDto(
    Guid OrderId,
    string OrderNumber,
    string TransactionId,
    decimal PaidAmount,
    string Currency,
    PaymentMethodType PaymentMethod,
    DateTime PaidAt);
