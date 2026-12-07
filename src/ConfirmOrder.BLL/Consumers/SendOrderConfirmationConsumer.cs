using ConfirmOrder.BLL.Features.VoiceFallback;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.BLL.WhatsApp;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Events;
using ConfirmOrder.Shared.Features.VoiceFallback;
using ConfirmOrder.Shared.Options;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.Consumers;

public class SendOrderConfirmationConsumer : IConsumer<OrderCreatedEvent>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;
    private readonly IWhatsAppProvider _whatsAppProvider;
    private readonly IVoiceFallbackService _voiceFallbackService;
    private readonly FeatureFlagsOptions _featureFlags;
    private readonly ILogger<SendOrderConfirmationConsumer> _logger;

    public SendOrderConfirmationConsumer(
        IUnitOfWork unitOfWork,
        ITenantProvider tenantProvider,
        IWhatsAppProvider whatsAppProvider,
        IVoiceFallbackService voiceFallbackService,
        IOptions<FeatureFlagsOptions> featureFlags,
        ILogger<SendOrderConfirmationConsumer> logger)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
        _whatsAppProvider = whatsAppProvider;
        _voiceFallbackService = voiceFallbackService;
        _featureFlags = featureFlags.Value;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var msg = context.Message;
        _tenantProvider.SetTenant(msg.TenantId);

        var order = await _unitOfWork.Orders.Query()
            .Include(o => o.Items)
            .Include(o => o.Tenant)
            .Include(o => o.TenantIntegration)
            .FirstOrDefaultAsync(o => o.Id == msg.OrderId, context.CancellationToken);

        if (order is null)
        {
            _logger.LogWarning("Order {OrderId} not found for tenant {TenantId} in SendOrderConfirmationConsumer.",
                msg.OrderId, msg.TenantId);
            return;
        }

        var payload = OrderMessageBuilder.BuildConfirmationMessage(order, order.Tenant.BrandName);

        var sendResult = await _whatsAppProvider.SendInteractiveMessageAsync(
            order.CustomerPhone,
            payload,
            order.TenantIntegration.WhatsAppPhoneNumberId,
            order.TenantIntegration.WhatsAppAccessToken,
            context.CancellationToken);

        var messageLog = MessageLog.CreateOutbound(
            order.TenantId,
            order.Id,
            order.CustomerPhone,
            payload.BodyText,
            sendResult);

        await _unitOfWork.MessageLogs.AddAsync(messageLog, context.CancellationToken);

        OrderStatusHistory history;
        if (sendResult.IsSuccess)
        {
            history = order.MarkConfirmationSent();
            order.Tenant.IncrementMessageUsage();
        }
        else
        {
            history = order.MarkConfirmationDeliveryFailed(sendResult.Error);
        }

        await _unitOfWork.OrderStatusHistories.AddAsync(history, context.CancellationToken);
        await _unitOfWork.SaveChangesAsync(context.CancellationToken);

        _logger.LogInformation("Processed OrderCreatedEvent for order {OrderNumber} -> WhatsApp status: {Status}",
            order.OrderNumber, messageLog.Status);

        // Feature 3 (#ivr-fallback): "مفيش واتساب؟ المكالمة تلقائية"
        // If Voice Fallback is enabled and WhatsApp delivery failed for a ProAiVoice tenant, trigger AI Voice Call.
        if (_featureFlags.EnableVoiceFallback && !sendResult.IsSuccess && order.Tenant.ShouldTriggerAiVoiceFallback())
        {
            _logger.LogInformation(
                "WhatsApp delivery failed for Order #{OrderNumber} (Tenant {TenantId}). Automatically triggering AI Voice Call fallback.",
                order.OrderNumber,
                order.TenantId);

            await _voiceFallbackService.ExecuteVoiceFallbackAsync(
                new TriggerVoiceFallbackRequest(
                    OrderId: order.Id,
                    Reason: VoiceFallbackReason.NoWhatsAppOnNumber,
                    SimulatedDecision: "CONFIRM"),
                context.CancellationToken);
        }
    }
}
