using ConfirmOrder.BLL.Features.PrepaidCheckout.Gateways;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.BLL.WhatsApp;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Features.PrepaidCheckout;
using ConfirmOrder.Shared.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.Features.PrepaidCheckout;

public class PrepaidOfferService : IPrepaidOfferService
{
    private const string DefaultWebBaseUrl = "https://localhost:7120";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentGatewayStrategy _paymentGateway;
    private readonly IWhatsAppProvider _whatsAppProvider;
    private readonly IStoreSyncService _storeSyncService;
    private readonly string _webBaseUrl;
    private readonly FeatureFlagsOptions _featureFlags;
    private readonly ILogger<PrepaidOfferService> _logger;

    public PrepaidOfferService(
        IUnitOfWork unitOfWork,
        IPaymentGatewayStrategy paymentGateway,
        IWhatsAppProvider whatsAppProvider,
        IStoreSyncService storeSyncService,
        IConfiguration configuration,
        IOptions<FeatureFlagsOptions> featureFlags,
        ILogger<PrepaidOfferService> logger)
    {
        _unitOfWork = unitOfWork;
        _paymentGateway = paymentGateway;
        _whatsAppProvider = whatsAppProvider;
        _storeSyncService = storeSyncService;
        _webBaseUrl = configuration["WebDashboardUrl"] ?? DefaultWebBaseUrl;
        _featureFlags = featureFlags.Value;
        _logger = logger;
    }

    public async Task<Result> TrySendPrepaidOfferAfterConfirmationAsync(
        Order order,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnablePrepaidCheckout)
            return Result.Success();
        // Strict Feature Gate: Only send if tenant's bundle includes Prepaid Upsell and it is enabled
        if (!order.Tenant.ShouldSendPrepaidUpsell())
        {
            _logger.LogDebug(
                "Prepaid upsell skipped for Order #{OrderNumber} (Tenant {TenantId} is on bundle {BundleTier}, EnablePrepaidUpsell={Enabled}).",
                order.OrderNumber,
                order.TenantId,
                order.Tenant.CurrentBundle,
                order.Tenant.EnablePrepaidUpsell);
            return Result.Success();
        }

        if (order.PaymentStatus == OrderPaymentStatus.PaidOnline)
            return Result.Success();

        var checkoutUrl = _paymentGateway.GenerateCheckoutUrl(order, _webBaseUrl);
        var discountPercent = order.Tenant.PrepaidDiscountPercent;
        var discountedTotal = order.AttachPrepaidOffer(discountPercent, checkoutUrl);

        var offerText = OrderMessageBuilder.BuildPrepaidDiscountOfferMessage(
            order.OrderNumber,
            order.Tenant.BrandName,
            order.TotalAmount,
            discountPercent,
            discountedTotal,
            order.Currency,
            checkoutUrl);

        var sendResult = await _whatsAppProvider.SendTextMessageAsync(
            order.CustomerPhone,
            offerText,
            order.TenantIntegration.WhatsAppPhoneNumberId,
            order.TenantIntegration.WhatsAppAccessToken,
            cancellationToken);

        var outboundLog = MessageLog.CreateOutbound(
            order.TenantId,
            order.Id,
            order.CustomerPhone,
            offerText,
            sendResult);

        await _unitOfWork.MessageLogs.AddAsync(outboundLog, cancellationToken);

        if (sendResult.IsSuccess)
        {
            order.Tenant.IncrementMessageUsage();
            _logger.LogInformation(
                "Sent Prepaid {Discount}% discount offer to {Phone} for Order #{OrderNumber} (Payable: {Payable} {Currency}, Url: {Url})",
                discountPercent,
                order.CustomerPhone,
                order.OrderNumber,
                discountedTotal,
                order.Currency,
                checkoutUrl);
        }
        else
        {
            _logger.LogWarning(
                "Failed to send Prepaid offer WhatsApp message for Order #{OrderNumber}: {Error}",
                order.OrderNumber,
                sendResult.Error);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<PrepaidCheckoutOrderDto>> GetCheckoutOrderDetailsAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnablePrepaidCheckout)
            return Result<PrepaidCheckoutOrderDto>.Failure("ميزة الدفع المسبق غير مفعلة حالياً.", ErrorCodes.FeatureDisabled);
        var order = await _unitOfWork.Orders.Query()
            .IgnoreQueryFilters()
            .Include(o => o.Tenant)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
            return Result<PrepaidCheckoutOrderDto>.Failure("الطلب غير موجود.", ErrorCodes.OrderNotFound);

        var discountPercent = order.PrepaidDiscountPercent ?? order.Tenant.PrepaidDiscountPercent;
        var discountAmount = Math.Round(order.TotalAmount * (discountPercent / 100m), 2);
        var finalPayable = order.DiscountedTotalAmount ?? Math.Max(1m, order.TotalAmount - discountAmount);

        var dto = new PrepaidCheckoutOrderDto(
            OrderId: order.Id,
            OrderNumber: order.OrderNumber,
            BrandName: order.Tenant.BrandName,
            CustomerName: order.CustomerName,
            CustomerPhone: order.CustomerPhone,
            OriginalAmount: order.TotalAmount,
            DiscountPercent: discountPercent,
            DiscountAmount: discountAmount,
            FinalPayableAmount: finalPayable,
            Currency: order.Currency,
            PaymentStatus: order.PaymentStatus,
            PaidWithMethod: order.PaidWithMethod,
            PaymentTransactionId: order.PaymentTransactionId,
            PaidAt: order.PaidAt,
            Items: order.Items.Select(i => new ParsedOrderItemDto(i.ProductName, i.Variant, i.Quantity, i.UnitPrice)).ToList());

        return Result<PrepaidCheckoutOrderDto>.Success(dto);
    }

    public async Task<Result<PrepaidPaymentResultDto>> CompletePaymentAsync(
        ProcessPrepaidPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnablePrepaidCheckout)
            return Result<PrepaidPaymentResultDto>.Failure("ميزة الدفع المسبق غير مفعلة حالياً.", ErrorCodes.FeatureDisabled);
        var order = await _unitOfWork.Orders.Query()
            .IgnoreQueryFilters()
            .Include(o => o.Tenant)
            .Include(o => o.TenantIntegration)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        if (order is null)
            return Result<PrepaidPaymentResultDto>.Failure("الطلب غير موجود.", ErrorCodes.OrderNotFound);

        if (order.PaymentStatus == OrderPaymentStatus.PaidOnline)
            return Result<PrepaidPaymentResultDto>.Failure("تم دفع هذا الطلب مسبقاً بالفعل.", ErrorCodes.OrderAlreadyPaid);

        if (order.DiscountedTotalAmount is null)
        {
            var checkoutUrl = _paymentGateway.GenerateCheckoutUrl(order, _webBaseUrl);
            order.AttachPrepaidOffer(order.Tenant.PrepaidDiscountPercent, checkoutUrl);
        }

        var gatewayResult = await _paymentGateway.ProcessPaymentAsync(
            order,
            request.PaymentMethod,
            request.PayerReference,
            cancellationToken);

        if (!gatewayResult.IsSuccess)
            return Result<PrepaidPaymentResultDto>.Failure(gatewayResult.Error!, gatewayResult.ErrorCode);

        var transactionId = gatewayResult.Value!;
        var history = order.MarkAsPaidOnline(request.PaymentMethod, transactionId);

        await _unitOfWork.OrderStatusHistories.AddAsync(history, cancellationToken);

        var paidAmount = order.DiscountedTotalAmount ?? order.TotalAmount;
        var receiptText = OrderMessageBuilder.BuildPrepaidPaymentReceiptMessage(
            order.OrderNumber,
            order.Tenant.BrandName,
            paidAmount,
            order.Currency,
            request.PaymentMethod,
            transactionId);

        var sendResult = await _whatsAppProvider.SendTextMessageAsync(
            order.CustomerPhone,
            receiptText,
            order.TenantIntegration.WhatsAppPhoneNumberId,
            order.TenantIntegration.WhatsAppAccessToken,
            cancellationToken);

        await _unitOfWork.MessageLogs.AddAsync(
            MessageLog.CreateOutbound(order.TenantId, order.Id, order.CustomerPhone, receiptText, sendResult),
            cancellationToken);

        await _storeSyncService.SyncOrderUpdateAsync(order, order.TenantIntegration, history.Note, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order #{OrderNumber} ({OrderId}) marked as PaidOnline ({Amount} {Currency}) via {Method}. TransactionId: {TransactionId}",
            order.OrderNumber,
            order.Id,
            paidAmount,
            order.Currency,
            request.PaymentMethod,
            transactionId);

        return Result<PrepaidPaymentResultDto>.Success(new PrepaidPaymentResultDto(
            OrderId: order.Id,
            OrderNumber: order.OrderNumber,
            TransactionId: transactionId,
            PaidAmount: paidAmount,
            Currency: order.Currency,
            PaymentMethod: request.PaymentMethod,
            PaidAt: order.PaidAt!.Value));
    }
}
