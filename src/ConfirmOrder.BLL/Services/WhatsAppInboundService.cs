using System.Text.Json;
using ConfirmOrder.BLL.Features.PrepaidCheckout;
using ConfirmOrder.BLL.Helpers;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.BLL.Templates;
using ConfirmOrder.BLL.WhatsApp;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.WhatsApp;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.Services;

public class WhatsAppInboundService : IWhatsAppInboundService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;
    private readonly IWhatsAppProvider _whatsAppProvider;
    private readonly IStoreSyncService _storeSyncService;
    private readonly IPrepaidOfferService _prepaidOfferService;
    private readonly FeatureFlagsOptions _featureFlags;
    private readonly ILogger<WhatsAppInboundService> _logger;

    public WhatsAppInboundService(
        IUnitOfWork unitOfWork,
        ITenantProvider tenantProvider,
        IWhatsAppProvider whatsAppProvider,
        IStoreSyncService storeSyncService,
        IPrepaidOfferService prepaidOfferService,
        IOptions<FeatureFlagsOptions> featureFlags,
        ILogger<WhatsAppInboundService> logger)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
        _whatsAppProvider = whatsAppProvider;
        _storeSyncService = storeSyncService;
        _prepaidOfferService = prepaidOfferService;
        _featureFlags = featureFlags.Value;
        _logger = logger;
    }

    public async Task<Result> HandleInboundAsync(
        InboundWhatsAppMessage message,
        CancellationToken cancellationToken = default)
    {
        _tenantProvider.SetTenant(message.TenantId);
        var normalizedPhone = PhoneNormalizer.Normalize(message.CustomerPhone);

        if (!string.IsNullOrWhiteSpace(message.ButtonId))
            return await HandleButtonClickAsync(message.TenantId, normalizedPhone, message.ButtonId.Trim(), message.ExternalMessageId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(message.TextBody))
            return await HandleTextReplyAsync(message.TenantId, normalizedPhone, message.TextBody.Trim(), message.ExternalMessageId, cancellationToken);

        return Result.Failure("Empty inbound WhatsApp message.", ErrorCodes.EmptyMessage);
    }

    public async Task<Result> HandleBaileysInboundAsync(
        BaileysInboundRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedPhone = PhoneNormalizer.Normalize(request.CustomerPhone);

        var query = _unitOfWork.Orders.Query()
            .IgnoreQueryFilters()
            .Where(o => o.CustomerPhone == normalizedPhone);

        if (request.TenantId.HasValue && request.TenantId.Value != Guid.Empty)
            query = query.Where(o => o.TenantId == request.TenantId.Value);

        var order = await query
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return Result.Success();

        return await HandleInboundAsync(
            new InboundWhatsAppMessage(
                order.TenantId,
                normalizedPhone,
                request.ButtonId,
                request.TextBody,
                request.ExternalMessageId),
            cancellationToken);
    }

    public async Task HandleMetaWebhookAsync(
        JsonElement payload,
        CancellationToken cancellationToken = default)
    {
        if (!payload.TryGetProperty("entry", out var entries))
            return;

        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("changes", out var changes))
                continue;

            foreach (var change in changes.EnumerateArray())
            {
                if (change.TryGetProperty("value", out var value))
                    await ProcessMetaWebhookChangeAsync(value, cancellationToken);
            }
        }
    }

    private async Task ProcessMetaWebhookChangeAsync(JsonElement value, CancellationToken cancellationToken)
    {
        var phoneNumberId = value.TryGetProperty("metadata", out var metadata)
            && metadata.TryGetProperty("phone_number_id", out var pid)
                ? pid.GetString()
                : null;

        if (string.IsNullOrWhiteSpace(phoneNumberId) || !value.TryGetProperty("messages", out var messages))
            return;

        var integration = await _unitOfWork.TenantIntegrations.Query()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.WhatsAppPhoneNumberId == phoneNumberId && i.IsActive, cancellationToken);

        if (integration is null)
            return;

        foreach (var msg in messages.EnumerateArray())
        {
            var inboundMessage = ExtractMetaInboundMessage(integration.TenantId, msg);
            if (inboundMessage is not null)
                await HandleInboundAsync(inboundMessage, cancellationToken);
        }
    }

    private static InboundWhatsAppMessage? ExtractMetaInboundMessage(Guid tenantId, JsonElement msg)
    {
        var from = msg.TryGetProperty("from", out var f) ? f.GetString() : null;
        if (string.IsNullOrWhiteSpace(from))
            return null;

        var msgId = msg.TryGetProperty("id", out var id) ? id.GetString() : null;
        var type = msg.TryGetProperty("type", out var t) ? t.GetString() : null;

        string? buttonId = null;
        string? textBody = null;

        if (type == "interactive"
            && msg.TryGetProperty("interactive", out var interactive)
            && interactive.TryGetProperty("button_reply", out var btnReply))
        {
            buttonId = btnReply.TryGetProperty("id", out var bid) ? bid.GetString() : null;
        }
        else if (type == "text" && msg.TryGetProperty("text", out var textObj))
        {
            textBody = textObj.TryGetProperty("body", out var tb) ? tb.GetString() : null;
        }

        return new InboundWhatsAppMessage(tenantId, from, buttonId, textBody, msgId);
    }

    private async Task<Result> HandleButtonClickAsync(
        Guid tenantId,
        string normalizedPhone,
        string buttonId,
        string? externalMessageId,
        CancellationToken cancellationToken)
    {
        var order = await _unitOfWork.Orders.Query()
            .Include(o => o.Tenant)
            .Include(o => o.TenantIntegration)
            .Where(o => o.CustomerPhone == normalizedPhone)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            _logger.LogWarning("Inbound button {ButtonId} from {Phone} had no matching order for tenant {TenantId}.",
                buttonId, normalizedPhone, tenantId);
            return Result.Failure("No matching order found for this customer.", ErrorCodes.OrderNotFound);
        }

        string replyText;
        CustomerActionType actionType;
        OrderStatusHistory history;

        switch (buttonId)
        {
            case WhatsAppButtonIds.ConfirmOrder:
                history = order.Confirm();
                actionType = CustomerActionType.ConfirmOrder;
                replyText = OrderMessageBuilder.BuildOrderConfirmedReply(order.OrderNumber, order.Tenant.BrandName);
                await ClearConversationStateAsync(normalizedPhone, cancellationToken);
                break;

            case WhatsAppButtonIds.CancelOrder:
                history = order.Cancel();
                actionType = CustomerActionType.CancelOrder;
                replyText = OrderMessageBuilder.BuildCancellationReasonPrompt(order.OrderNumber);
                await SetAwaitingCancellationReasonAsync(tenantId, order.Id, normalizedPhone, cancellationToken);
                break;

            case WhatsAppButtonIds.RequestSupport:
                history = order.RequestSupport();
                actionType = CustomerActionType.RequestSupport;
                replyText = OrderMessageBuilder.BuildSupportRequestedReply(order.OrderNumber);
                await ClearConversationStateAsync(normalizedPhone, cancellationToken);
                break;

            default:
                return Result.Failure($"Unknown button action '{buttonId}'.", ErrorCodes.UnknownAction);
        }

        await RecordInboundAndSyncOrderAsync(
            tenantId,
            order,
            normalizedPhone,
            buttonId,
            actionType,
            externalMessageId,
            history,
            history.Note,
            cancellationToken);

        await SendAndLogOutboundTextAsync(tenantId, order, normalizedPhone, replyText, cancellationToken);

        if (_featureFlags.EnablePrepaidCheckout && buttonId == WhatsAppButtonIds.ConfirmOrder)
        {
            await _prepaidOfferService.TrySendPrepaidOfferAfterConfirmationAsync(order, cancellationToken);
        }

        _logger.LogInformation("Processed button {ButtonId} for order {OrderNumber} (Tenant {TenantId}) -> {Status}.",
            buttonId, order.OrderNumber, tenantId, order.Status);

        return Result.Success();
    }

    private async Task<Result> HandleTextReplyAsync(
        Guid tenantId,
        string normalizedPhone,
        string textBody,
        string? externalMessageId,
        CancellationToken cancellationToken)
    {
        var state = await _unitOfWork.ConversationStates.Query()
            .Where(s => s.CustomerPhone == normalizedPhone
                     && s.IsAwaitingCancellationReason
                     && s.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (state is null)
        {
            var mappedButtonId = MapTextToButtonId(textBody);
            if (mappedButtonId is not null)
                return await HandleButtonClickAsync(tenantId, normalizedPhone, mappedButtonId, externalMessageId, cancellationToken);

            _logger.LogInformation("Inbound text from {Phone} ignored (no active cancellation reason state).", normalizedPhone);
            return Result.Success();
        }

        var order = await _unitOfWork.Orders.Query()
            .Include(o => o.TenantIntegration)
            .FirstOrDefaultAsync(o => o.Id == state.OrderId, cancellationToken);

        if (order is null)
            return Result.Failure("Associated order not found.", ErrorCodes.OrderNotFound);

        var history = order.Cancel(reason: textBody);
        state.Complete();

        await RecordInboundAndSyncOrderAsync(
            tenantId,
            order,
            normalizedPhone,
            textBody,
            CustomerActionType.CancellationReasonReply,
            externalMessageId,
            history,
            $"سبب إلغاء العميل: {textBody}",
            cancellationToken);

        await SendAndLogOutboundTextAsync(
            tenantId,
            order,
            normalizedPhone,
            OrderMessageBuilder.BuildCancellationRecordedReply(order.OrderNumber),
            cancellationToken);

        _logger.LogInformation("Recorded cancellation reason for order {OrderNumber} (Tenant {TenantId}): {Reason}",
            order.OrderNumber, tenantId, textBody);

        return Result.Success();
    }

    private async Task RecordInboundAndSyncOrderAsync(
        Guid tenantId,
        Order order,
        string normalizedPhone,
        string content,
        CustomerActionType actionType,
        string? externalMessageId,
        OrderStatusHistory history,
        string? syncNote,
        CancellationToken cancellationToken)
    {
        var inboundLog = MessageLog.CreateInbound(
            tenantId,
            order.Id,
            normalizedPhone,
            content,
            actionType,
            externalMessageId);

        await _unitOfWork.MessageLogs.AddAsync(inboundLog, cancellationToken);
        await _unitOfWork.OrderStatusHistories.AddAsync(history, cancellationToken);

        var synced = await _storeSyncService.SyncOrderUpdateAsync(order, order.TenantIntegration, syncNote, cancellationToken);
        if (synced)
            order.MarkSyncedToStore();

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string? MapTextToButtonId(string textBody)
    {
        var normalized = textBody.Trim().ToLowerInvariant();
        return normalized switch
        {
            "1" or "1️⃣" or "تأكيد" or "تاكيد" or "تأكيد الأوردر" or "تاكيد الاوردر" or "تأكيد الطلب" or "تاكيد الطلب" or "confirm" => WhatsAppButtonIds.ConfirmOrder,
            "2" or "2️⃣" or "إلغاء" or "الغاء" or "إلغاء الأوردر" or "الغاء الاوردر" or "إلغاء الطلب" or "الغاء الطلب" or "cancel" => WhatsAppButtonIds.CancelOrder,
            "3" or "3️⃣" or "دعم" or "طلب الدعم" or "طلب دعم" or "support" => WhatsAppButtonIds.RequestSupport,
            _ => null
        };
    }

    private async Task SetAwaitingCancellationReasonAsync(
        Guid tenantId,
        Guid orderId,
        string normalizedPhone,
        CancellationToken cancellationToken)
    {
        await ClearConversationStateAsync(normalizedPhone, cancellationToken);
        var state = CustomerConversationState.CreateAwaitingCancellationReason(tenantId, orderId, normalizedPhone);
        await _unitOfWork.ConversationStates.AddAsync(state, cancellationToken);
    }

    private async Task ClearConversationStateAsync(string normalizedPhone, CancellationToken cancellationToken)
    {
        var activeStates = await _unitOfWork.ConversationStates.FindAsync(
            s => s.CustomerPhone == normalizedPhone && s.IsAwaitingCancellationReason,
            cancellationToken);

        foreach (var state in activeStates)
            state.Complete();
    }

    private async Task SendAndLogOutboundTextAsync(
        Guid tenantId,
        Order order,
        string phone,
        string text,
        CancellationToken cancellationToken)
    {
        var sendResult = await _whatsAppProvider.SendTextMessageAsync(
            phone,
            text,
            order.TenantIntegration.WhatsAppPhoneNumberId,
            order.TenantIntegration.WhatsAppAccessToken,
            cancellationToken);

        var outboundLog = MessageLog.CreateOutbound(tenantId, order.Id, phone, text, sendResult);
        await _unitOfWork.MessageLogs.AddAsync(outboundLog, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
