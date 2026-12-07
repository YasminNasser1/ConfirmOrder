using ConfirmOrder.BLL.Features.PrepaidCheckout;
using ConfirmOrder.BLL.Features.VoiceFallback.Providers;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Features.VoiceFallback;
using ConfirmOrder.Shared.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.Features.VoiceFallback;

public class VoiceFallbackService : IVoiceFallbackService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAiVoiceCallProvider _voiceCallProvider;
    private readonly IPrepaidOfferService _prepaidOfferService;
    private readonly IStoreSyncService _storeSyncService;
    private readonly FeatureFlagsOptions _featureFlags;
    private readonly ILogger<VoiceFallbackService> _logger;

    public VoiceFallbackService(
        IUnitOfWork unitOfWork,
        IAiVoiceCallProvider voiceCallProvider,
        IPrepaidOfferService prepaidOfferService,
        IStoreSyncService storeSyncService,
        IOptions<FeatureFlagsOptions> featureFlags,
        ILogger<VoiceFallbackService> logger)
    {
        _unitOfWork = unitOfWork;
        _voiceCallProvider = voiceCallProvider;
        _prepaidOfferService = prepaidOfferService;
        _storeSyncService = storeSyncService;
        _featureFlags = featureFlags.Value;
        _logger = logger;
    }

    public async Task<Result<VoiceCallLogDto>> ExecuteVoiceFallbackAsync(
        TriggerVoiceFallbackRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnableVoiceFallback)
            return Result<VoiceCallLogDto>.Failure("ميزة المكالمات الصوتية التلقائية غير مفعلة حالياً.", ErrorCodes.FeatureDisabled);
        var order = await _unitOfWork.Orders.Query()
            .IgnoreQueryFilters()
            .Include(o => o.Tenant)
            .Include(o => o.TenantIntegration)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        if (order is null)
            return Result<VoiceCallLogDto>.Failure("الطلب غير موجود.", ErrorCodes.OrderNotFound);

        // Strict Feature Gate: Verify tenant is subscribed to ProAiVoice bundle and has feature enabled
        if (!order.Tenant.CanUseAiVoiceFallbackFeature() || !order.Tenant.EnableAiVoiceFallback)
        {
            _logger.LogWarning(
                "Voice call fallback rejected for Order #{OrderNumber}: Tenant {TenantId} is on bundle {BundleTier} (EnableAiVoiceFallback={Enabled}).",
                order.OrderNumber,
                order.TenantId,
                order.Tenant.CurrentBundle,
                order.Tenant.EnableAiVoiceFallback);

            return Result<VoiceCallLogDto>.Failure(
                "ميزة المكالمات الصوتية التلقائية بالذكاء الاصطناعي غير مفعلة في باقتك الحالية (متاحة فقط في باقة Pro).",
                ErrorCodes.FeatureNotInBundle);
        }

        if (!order.Tenant.ShouldTriggerAiVoiceFallback())
        {
            _logger.LogWarning(
                "Voice call fallback rejected for Order #{OrderNumber}: Tenant {TenantId} has insufficient credits ({Remaining}).",
                order.OrderNumber,
                order.TenantId,
                order.Tenant.RemainingMessages);

            return Result<VoiceCallLogDto>.Failure(
                "رصيد الباقة الحالي غير كافٍ لإجراء مكالمة الذكاء الاصطناعي.",
                ErrorCodes.QuotaExceeded);
        }

        var callResult = await _voiceCallProvider.PlaceOrderConfirmationCallAsync(
            order,
            order.Tenant.BrandName,
            request.Reason,
            request.SimulatedDecision,
            request.CancellationReason,
            cancellationToken);

        if (!callResult.IsSuccess)
            return Result<VoiceCallLogDto>.Failure(callResult.Error!, ErrorCodes.VoiceCallFailed);

        var outcome = callResult.Value!;
        var history = order.ApplyVoiceCallOutcome(request.Reason, outcome.IsConfirmed, outcome.CustomerDecisionNote);
        order.Tenant.IncrementMessageUsage(DomainDefaults.VoiceCallCreditCost);

        var voiceLog = VoiceCallLog.Create(
            order.TenantId,
            order.Id,
            order.CustomerPhone,
            request.Reason,
            order.VoiceCallStatus,
            outcome.Transcript,
            outcome.CustomerDecisionNote,
            outcome.DurationSeconds,
            outcome.ExternalCallId);

        await _unitOfWork.VoiceCallLogs.AddAsync(voiceLog, cancellationToken);
        await _unitOfWork.OrderStatusHistories.AddAsync(history, cancellationToken);

        var synced = await _storeSyncService.SyncOrderUpdateAsync(order, order.TenantIntegration, history.Note, cancellationToken);
        if (synced)
            order.MarkSyncedToStore();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // If the customer confirmed during the AI voice call and Prepaid 5% Upsell is enabled, send the payment offer.
        if (_featureFlags.EnablePrepaidCheckout && outcome.IsConfirmed && order.Tenant.ShouldSendPrepaidUpsell())
        {
            await _prepaidOfferService.TrySendPrepaidOfferAfterConfirmationAsync(order, cancellationToken);
        }

        _logger.LogInformation(
            "Executed AI Voice Call fallback for Order #{OrderNumber} (Tenant {TenantId}, Reason: {Reason}) -> Status: {Status}",
            order.OrderNumber,
            order.TenantId,
            request.Reason,
            order.Status);

        return Result<VoiceCallLogDto>.Success(new VoiceCallLogDto(
            Id: voiceLog.Id,
            OrderId: order.Id,
            OrderNumber: order.OrderNumber,
            CustomerPhone: order.CustomerPhone,
            Reason: voiceLog.Reason,
            Status: voiceLog.Status,
            Transcript: voiceLog.Transcript,
            CustomerDecisionNote: voiceLog.CustomerDecisionNote,
            DurationSeconds: voiceLog.DurationSeconds,
            CreatedAt: voiceLog.CreatedAt));
    }

    public async Task<int> ProcessUnreadOrdersFallbackBatchAsync(CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnableVoiceFallback)
            return 0;

        var now = DateTime.UtcNow;

        // Only query orders belonging to active ProAiVoice tenants who have EnableAiVoiceFallback = true
        var candidateOrders = await _unitOfWork.Orders.Query()
            .IgnoreQueryFilters()
            .Include(o => o.Tenant)
            .Where(o => (o.Status == OrderStatus.ConfirmationSent || o.Status == OrderStatus.Pending)
                     && o.VoiceCallStatus == VoiceCallStatus.NotRequired
                     && o.Tenant.IsActive
                     && o.Tenant.CurrentBundle == BundleTier.ProAiVoice
                     && o.Tenant.EnableAiVoiceFallback)
            .OrderBy(o => o.CreatedAt)
            .Take(25)
            .ToListAsync(cancellationToken);

        var processedCount = 0;

        foreach (var order in candidateOrders)
        {
            var deadline = order.CreatedAt.AddMinutes(order.Tenant.VoiceCallFallbackDelayMinutes);
            if (now < deadline)
                continue;

            if (!order.Tenant.ShouldTriggerAiVoiceFallback())
                continue;

            _logger.LogInformation(
                "Order #{OrderNumber} (Tenant {TenantId}) exceeded {Delay}m without WhatsApp reply. Converting to AI Voice Call.",
                order.OrderNumber,
                order.TenantId,
                order.Tenant.VoiceCallFallbackDelayMinutes);

            var result = await ExecuteVoiceFallbackAsync(
                new TriggerVoiceFallbackRequest(
                    OrderId: order.Id,
                    Reason: VoiceFallbackReason.MessageUnreadOrIgnored,
                    SimulatedDecision: "CONFIRM"),
                cancellationToken);

            if (result.IsSuccess)
                processedCount++;
        }

        return processedCount;
    }
}
