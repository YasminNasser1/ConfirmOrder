using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Features.Bundles;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Features.Bundles;

public class BundleService : IBundleService
{
    private static readonly IReadOnlyList<BundlePackageDefinitionDto> AvailablePackages =
    [
        new(
            PackageCode: "BUNDLE_STARTER_500",
            Title: "الباقة الأساسية (Starter)",
            Subtitle: "تأكيد الأوردرات تلقائياً عبر الواتساب",
            Tier: BundleTier.StarterConfirmation,
            MessagesCount: 500,
            PriceEgp: 500m,
            PricePerMessageEgp: 1.00m,
            IncludesPrepaidUpsell: false,
            IncludesAiVoiceFallback: false,
            IsPopular: false,
            Features:
            [
                "500 رسالة تأكيد واتساب (1 ج.م / رسالة)",
                "تأكيد وإلغاء الطلب وتسجيل سبب الإلغاء تلقائياً",
                "مزامنة فورية مع EasyOrder و Shopify والمتاجر الخاصة",
                "لا يتم إرسال عروض دفع أو مكالمات إضافية لعملائك"
            ]),
        new(
            PackageCode: "BUNDLE_GROWTH_2000",
            Title: "باقة التحصيل قبل الشحن (Growth)",
            Subtitle: "تأكيد واتساب + عرض خصم 5% للدفع أونلاين قبل الشحن",
            Tier: BundleTier.GrowthPrepaid,
            MessagesCount: 2000,
            PriceEgp: 2000m,
            PricePerMessageEgp: 1.00m,
            IncludesPrepaidUpsell: true,
            IncludesAiVoiceFallback: false,
            IsPopular: true,
            Features:
            [
                "2,000 رسالة واتساب شاملة التأكيد وعروض الدفع (1 ج.م / رسالة)",
                "ميزة 'تقبض فلوسك قبل الشحن': عرض خصم 5% فوري بعد التأكيد",
                "صفحة دفع ذكية تدعم Apple Pay وفيزا والمحفظة الإلكترونية",
                "تقليل نسبة المرتجعات وتحويل الدفع عند الاستلام إلى مدفوع مسبقاً"
            ]),
        new(
            PackageCode: "BUNDLE_PRO_5000",
            Title: "باقة مفيش طلب يضيع (Pro AI Voice)",
            Subtitle: "تأكيد واتساب + الدفع قبل الشحن + مكالمات صوتية بالذكاء الاصطناعي",
            Tier: BundleTier.ProAiVoice,
            MessagesCount: 5000,
            PriceEgp: 5000m,
            PricePerMessageEgp: 1.00m,
            IncludesPrepaidUpsell: true,
            IncludesAiVoiceFallback: true,
            IsPopular: false,
            Features:
            [
                "5,000 نقطة رصيد شاملة الرسائل ومكالمات الـ AI",
                "شاملة ميزة 'تقبض فلوسك قبل الشحن' (Apple Pay / فيزا / المحفظة)",
                "ميزة 'مفيش طلب يضيع': مكالمة AI صوتية تلقائية لو الرقم مفيش عليه واتساب",
                "متابعة تلقائية بمكالمة AI طبيعية لو الرسالة ما اتقرأتش أو العميل تجاهلها"
            ])
    ];

    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;
    private readonly ConfirmOrder.Shared.Options.FeatureFlagsOptions _featureFlags;
    private readonly ILogger<BundleService> _logger;

    public BundleService(
        IUnitOfWork unitOfWork,
        ITenantProvider tenantProvider,
        Microsoft.Extensions.Options.IOptions<ConfirmOrder.Shared.Options.FeatureFlagsOptions> featureFlags,
        ILogger<BundleService> logger)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
        _featureFlags = featureFlags.Value;
        _logger = logger;
    }

    public IReadOnlyList<BundlePackageDefinitionDto> GetAvailableBundlePackages() => AvailablePackages;

    public async Task<Result<TenantBundleSettingsDto>> GetCurrentTenantBundleSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        var tenantResult = await GetCurrentTenantAsync(cancellationToken);
        if (!tenantResult.IsSuccess)
            return Result<TenantBundleSettingsDto>.Failure(tenantResult.Error!, tenantResult.ErrorCode);

        return Result<TenantBundleSettingsDto>.Success(MapToSettingsDto(tenantResult.Value!));
    }

    public async Task<Result<TenantBundleSettingsDto>> SubscribeToBundleAsync(
        SubscribeBundleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnableBundles)
            return Result<TenantBundleSettingsDto>.Failure("ميزة الباقات غير مفعلة حالياً.", ErrorCodes.FeatureDisabled);
        var tenantResult = await GetCurrentTenantAsync(cancellationToken);
        if (!tenantResult.IsSuccess)
            return Result<TenantBundleSettingsDto>.Failure(tenantResult.Error!, tenantResult.ErrorCode);

        var tenant = tenantResult.Value!;
        var previousBundle = tenant.CurrentBundle;

        tenant.SubscribeToBundle(request.BundleTier, request.MessagesCount);

        _unitOfWork.Tenants.Update(tenant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Tenant {TenantId} ({BrandName}) subscribed to bundle {BundleTier} (was {PreviousBundle}) with +{AddedMessages} credits. Total quota: {TotalQuota}, PrepaidEnabled: {PrepaidEnabled}, AiVoiceEnabled: {AiVoiceEnabled}",
            tenant.Id,
            tenant.BrandName,
            tenant.CurrentBundle,
            previousBundle,
            request.MessagesCount,
            tenant.MonthlyMessageQuota,
            tenant.EnablePrepaidUpsell,
            tenant.EnableAiVoiceFallback);

        return Result<TenantBundleSettingsDto>.Success(MapToSettingsDto(tenant));
    }

    public async Task<Result<TenantBundleSettingsDto>> UpdateAutomationSettingsAsync(
        UpdateBundleAutomationSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_featureFlags.EnableBundles)
            return Result<TenantBundleSettingsDto>.Failure("إعدادات الباقات غير مفعلة حالياً.", ErrorCodes.FeatureDisabled);
        var tenantResult = await GetCurrentTenantAsync(cancellationToken);
        if (!tenantResult.IsSuccess)
            return Result<TenantBundleSettingsDto>.Failure(tenantResult.Error!, tenantResult.ErrorCode);

        var tenant = tenantResult.Value!;

        if (request.EnablePrepaidUpsell && !tenant.CanUsePrepaidUpsellFeature())
        {
            _logger.LogWarning(
                "Tenant {TenantId} attempted to enable Prepaid Upsell while on {CurrentBundle} bundle.",
                tenant.Id, tenant.CurrentBundle);
            return Result<TenantBundleSettingsDto>.Failure(
                "ميزة الدفع المسبق قبل الشحن متاحة فقط في باقة Growth أو Pro. يرجى ترقية باقتك أولاً.",
                ErrorCodes.FeatureNotInBundle);
        }

        if (request.EnableAiVoiceFallback && !tenant.CanUseAiVoiceFallbackFeature())
        {
            _logger.LogWarning(
                "Tenant {TenantId} attempted to enable AI Voice Fallback while on {CurrentBundle} bundle.",
                tenant.Id, tenant.CurrentBundle);
            return Result<TenantBundleSettingsDto>.Failure(
                "ميزة المكالمات الصوتية التلقائية بالذكاء الاصطناعي متاحة فقط في باقة Pro. يرجى ترقية باقتك أولاً.",
                ErrorCodes.FeatureNotInBundle);
        }

        tenant.UpdateAutomationSettings(
            request.EnablePrepaidUpsell,
            request.PrepaidDiscountPercent,
            request.EnableAiVoiceFallback,
            request.VoiceCallFallbackDelayMinutes);

        _unitOfWork.Tenants.Update(tenant);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated automation settings for tenant {TenantId}: PrepaidUpsell={PrepaidUpsell} ({Discount}%), AiVoiceFallback={AiVoiceFallback} (Delay={Delay}m)",
            tenant.Id,
            tenant.EnablePrepaidUpsell,
            tenant.PrepaidDiscountPercent,
            tenant.EnableAiVoiceFallback,
            tenant.VoiceCallFallbackDelayMinutes);

        return Result<TenantBundleSettingsDto>.Success(MapToSettingsDto(tenant));
    }

    private async Task<Result<Tenant>> GetCurrentTenantAsync(CancellationToken cancellationToken)
    {
        if (_tenantProvider.CurrentTenantId is not Guid tenantId)
            return Result<Tenant>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var tenant = await _unitOfWork.Tenants.GetByIdAsync(tenantId, cancellationToken);
        return tenant is null
            ? Result<Tenant>.Failure("Tenant not found.", ErrorCodes.NotFound)
            : Result<Tenant>.Success(tenant);
    }

    private static TenantBundleSettingsDto MapToSettingsDto(Tenant tenant)
    {
        return new TenantBundleSettingsDto(
            TenantId: tenant.Id,
            StoreName: tenant.Name,
            BrandName: tenant.BrandName,
            CurrentBundle: tenant.CurrentBundle,
            MonthlyMessageQuota: tenant.MonthlyMessageQuota,
            UsedMessagesThisMonth: tenant.UsedMessagesThisMonth,
            RemainingMessages: tenant.RemainingMessages,
            CanUsePrepaidUpsell: tenant.CanUsePrepaidUpsellFeature(),
            EnablePrepaidUpsell: tenant.EnablePrepaidUpsell,
            PrepaidDiscountPercent: tenant.PrepaidDiscountPercent,
            CanUseAiVoiceFallback: tenant.CanUseAiVoiceFallbackFeature(),
            EnableAiVoiceFallback: tenant.EnableAiVoiceFallback,
            VoiceCallFallbackDelayMinutes: tenant.VoiceCallFallbackDelayMinutes);
    }
}
