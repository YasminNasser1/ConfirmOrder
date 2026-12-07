using System.Security.Cryptography;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class TenantIntegration : BaseEntity, ITenantEntity
{
    private const string ApiKeyPrefix = "co_live_";
    private const string WebhookSecretPrefix = "whsec_";

    public Guid TenantId { get; set; }
    public PlatformType PlatformType { get; set; }
    public string StoreUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;

    public string? StoreApiAccessToken { get; set; }
    public string? StoreSyncWebhookUrl { get; set; }

    public string? WhatsAppPhoneNumberId { get; set; }
    public string? WhatsAppAccessToken { get; set; }
    public bool IsActive { get; set; } = true;

    public Tenant Tenant { get; set; } = null!;
    public ICollection<Order> Orders { get; set; } = [];

    public void RotateCredentials()
    {
        ApiKey = GenerateSecretToken(ApiKeyPrefix);
        WebhookSecret = GenerateSecretToken(WebhookSecretPrefix);
        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateDetails(
        string storeUrl,
        string? storeSyncWebhookUrl,
        string? storeApiAccessToken,
        string? whatsAppPhoneNumberId,
        string? whatsAppAccessToken,
        bool isActive,
        string? webhookSecret = null)
    {
        StoreUrl = NormalizeUrl(storeUrl);
        StoreSyncWebhookUrl = storeSyncWebhookUrl?.Trim();

        if (!string.IsNullOrWhiteSpace(storeApiAccessToken))
            StoreApiAccessToken = storeApiAccessToken.Trim();

        if (!string.IsNullOrWhiteSpace(webhookSecret))
            WebhookSecret = webhookSecret.Trim();

        WhatsAppPhoneNumberId = whatsAppPhoneNumberId?.Trim();

        if (!string.IsNullOrWhiteSpace(whatsAppAccessToken))
            WhatsAppAccessToken = whatsAppAccessToken.Trim();

        IsActive = isActive;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetWhatsAppCredentials(string phoneNumberId, string accessToken)
    {
        WhatsAppPhoneNumberId = phoneNumberId.Trim();
        WhatsAppAccessToken = accessToken.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public static TenantIntegration Create(
        Guid tenantId,
        PlatformType platformType,
        string storeUrl,
        string? storeSyncWebhookUrl,
        string? storeApiAccessToken,
        string? whatsAppPhoneNumberId,
        string? whatsAppAccessToken)
    {
        var integration = new TenantIntegration
        {
            TenantId = tenantId,
            PlatformType = platformType,
            StoreUrl = NormalizeUrl(storeUrl),
            StoreSyncWebhookUrl = storeSyncWebhookUrl?.Trim(),
            StoreApiAccessToken = storeApiAccessToken?.Trim(),
            WhatsAppPhoneNumberId = whatsAppPhoneNumberId?.Trim(),
            WhatsAppAccessToken = whatsAppAccessToken?.Trim(),
            IsActive = true
        };

        integration.RotateCredentials();
        return integration;
    }

    private static string NormalizeUrl(string url) => url.Trim().TrimEnd('/');

    private static string GenerateSecretToken(string prefix)
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return prefix + Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
