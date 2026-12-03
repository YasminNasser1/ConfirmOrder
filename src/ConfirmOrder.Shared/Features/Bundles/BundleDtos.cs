using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.Features.Bundles;

public record BundlePackageDefinitionDto(
    string PackageCode,
    string Title,
    string Subtitle,
    BundleTier Tier,
    int MessagesCount,
    decimal PriceEgp,
    decimal PricePerMessageEgp,
    bool IncludesPrepaidUpsell,
    bool IncludesAiVoiceFallback,
    bool IsPopular,
    IReadOnlyList<string> Features);

public record TenantBundleSettingsDto(
    Guid TenantId,
    string StoreName,
    string BrandName,
    BundleTier CurrentBundle,
    int MonthlyMessageQuota,
    int UsedMessagesThisMonth,
    int RemainingMessages,
    bool CanUsePrepaidUpsell,
    bool EnablePrepaidUpsell,
    decimal PrepaidDiscountPercent,
    bool CanUseAiVoiceFallback,
    bool EnableAiVoiceFallback,
    int VoiceCallFallbackDelayMinutes);

public record SubscribeBundleRequest(
    [Required] BundleTier BundleTier,
    [Range(100, 100000)] int MessagesCount);

public record UpdateBundleAutomationSettingsRequest(
    bool EnablePrepaidUpsell,
    [Range(1, 50)] decimal PrepaidDiscountPercent,
    bool EnableAiVoiceFallback,
    [Range(1, 1440)] int VoiceCallFallbackDelayMinutes);
