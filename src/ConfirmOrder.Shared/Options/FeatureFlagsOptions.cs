namespace ConfirmOrder.Shared.Options;

public class FeatureFlagsOptions
{
    public const string SectionName = "FeatureFlags";

    /// <summary>
    /// Enables Bundle plans, subscription tiers, and automation settings UI/endpoints (Release 2).
    /// </summary>
    public bool EnableBundles { get; set; } = false;

    /// <summary>
    /// Enables 5% Prepaid discount offer after WhatsApp order confirmation and online checkout pages (Release 2).
    /// </summary>
    public bool EnablePrepaidCheckout { get; set; } = false;

    /// <summary>
    /// Enables AI Voice Call fallback for failed/unread WhatsApp confirmations and background polling worker (Release 2).
    /// </summary>
    public bool EnableVoiceFallback { get; set; } = false;

    /// <summary>
    /// Enables manual test/simulation buttons in the merchant dashboard (enabled in Development, disabled in Production).
    /// </summary>
    public bool EnableSimulationTools { get; set; } = false;
}
