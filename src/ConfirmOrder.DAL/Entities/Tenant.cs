using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class Tenant : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string OwnerEmail { get; set; } = string.Empty;
    public string OwnerPhone { get; set; } = string.Empty;
    public SubscriptionStatus SubscriptionStatus { get; set; } = SubscriptionStatus.Trial;
    public BundleTier CurrentBundle { get; set; } = BundleTier.StarterConfirmation;

    public int MonthlyMessageQuota { get; set; } = DomainDefaults.DefaultTrialQuota;
    public int UsedMessagesThisMonth { get; set; }
    public DateTime? SubscriptionExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;

    // Feature 2: Prepaid 5% Discount Upsell Settings ("4. تقبض فلوسك قبل الشحن")
    public bool EnablePrepaidUpsell { get; set; }
    public decimal PrepaidDiscountPercent { get; set; } = DomainDefaults.DefaultPrepaidDiscountPercent;

    // Feature 3: AI Voice Call Fallback Settings ("مفيش طلب يضيع - #ivr-fallback")
    public bool EnableAiVoiceFallback { get; set; }
    public int VoiceCallFallbackDelayMinutes { get; set; } = DomainDefaults.DefaultVoiceFallbackDelayMinutes;

    public ICollection<User> Users { get; set; } = [];
    public ICollection<TenantIntegration> Integrations { get; set; } = [];
    public ICollection<Order> Orders { get; set; } = [];

    public int RemainingMessages => Math.Max(0, MonthlyMessageQuota - UsedMessagesThisMonth);

    public bool HasExceededMonthlyQuota() => UsedMessagesThisMonth >= MonthlyMessageQuota;

    public bool CanUsePrepaidUpsellFeature()
        => IsActive && CurrentBundle is BundleTier.GrowthPrepaid or BundleTier.ProAiVoice;

    public bool ShouldSendPrepaidUpsell()
        => CanUsePrepaidUpsellFeature() && EnablePrepaidUpsell;

    public bool CanUseAiVoiceFallbackFeature()
        => IsActive && CurrentBundle == BundleTier.ProAiVoice;

    public bool ShouldTriggerAiVoiceFallback()
        => CanUseAiVoiceFallbackFeature()
           && EnableAiVoiceFallback
           && RemainingMessages >= DomainDefaults.VoiceCallCreditCost;

    public void IncrementMessageUsage(int credits = 1)
    {
        UsedMessagesThisMonth += Math.Max(1, credits);
        UpdatedAt = DateTime.UtcNow;
    }

    public void SubscribeToBundle(BundleTier tier, int addedMessagesCount)
    {
        CurrentBundle = tier;
        SubscriptionStatus = SubscriptionStatus.Active;
        MonthlyMessageQuota += Math.Max(0, addedMessagesCount);
        SubscriptionExpiresAt = DateTime.UtcNow.AddDays(30);

        // Enforce strict feature gating based on the selected bundle tier
        switch (tier)
        {
            case BundleTier.StarterConfirmation:
                EnablePrepaidUpsell = false;
                EnableAiVoiceFallback = false;
                break;

            case BundleTier.GrowthPrepaid:
                EnablePrepaidUpsell = true;
                EnableAiVoiceFallback = false;
                break;

            case BundleTier.ProAiVoice:
                EnablePrepaidUpsell = true;
                EnableAiVoiceFallback = true;
                break;
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateAutomationSettings(
        bool enablePrepaidUpsell,
        decimal prepaidDiscountPercent,
        bool enableAiVoiceFallback,
        int voiceCallDelayMinutes)
    {
        EnablePrepaidUpsell = CanUsePrepaidUpsellFeature() && enablePrepaidUpsell;
        PrepaidDiscountPercent = Math.Clamp(prepaidDiscountPercent, 1m, 50m);

        EnableAiVoiceFallback = CanUseAiVoiceFallbackFeature() && enableAiVoiceFallback;
        VoiceCallFallbackDelayMinutes = Math.Clamp(voiceCallDelayMinutes, 1, 1440);
        UpdatedAt = DateTime.UtcNow;
    }

    public static Tenant CreateTrial(string storeName, string brandName, string normalizedEmail, string phone)
    {
        return new Tenant
        {
            Name = storeName.Trim(),
            BrandName = brandName.Trim(),
            OwnerEmail = normalizedEmail,
            OwnerPhone = phone.Trim(),
            SubscriptionStatus = SubscriptionStatus.Trial,
            CurrentBundle = BundleTier.StarterConfirmation,
            MonthlyMessageQuota = DomainDefaults.DefaultTrialQuota,
            SubscriptionExpiresAt = DateTime.UtcNow.AddDays(DomainDefaults.DefaultTrialDays),
            PrepaidDiscountPercent = DomainDefaults.DefaultPrepaidDiscountPercent,
            VoiceCallFallbackDelayMinutes = DomainDefaults.DefaultVoiceFallbackDelayMinutes,
            IsActive = true
        };
    }
}
