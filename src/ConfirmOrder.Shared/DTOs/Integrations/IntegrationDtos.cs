using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.DTOs.Integrations;

public record CreateIntegrationRequest(
    [Required] PlatformType PlatformType,
    [Required, Url, MaxLength(500)] string StoreUrl,
    [MaxLength(500)] string? StoreSyncWebhookUrl,
    string? StoreApiAccessToken,
    [MaxLength(100)] string? WhatsAppPhoneNumberId,
    string? WhatsAppAccessToken);

public record UpdateIntegrationRequest(
    [Required, Url, MaxLength(500)] string StoreUrl,
    [MaxLength(500)] string? StoreSyncWebhookUrl,
    string? StoreApiAccessToken,
    [MaxLength(100)] string? WhatsAppPhoneNumberId,
    string? WhatsAppAccessToken,
    bool IsActive,
    [MaxLength(256)] string? WebhookSecret = null);

public record EmbeddedSignupCallbackRequest(
    [Required] Guid IntegrationId,
    [Required] string Code,
    [Required] string PhoneNumberId,
    string? WabaId);

public record IntegrationResponse(
    Guid Id,
    Guid TenantId,
    PlatformType PlatformType,
    string StoreUrl,
    string ApiKey,
    string WebhookSecret,
    string WebhookUrl,
    string? StoreSyncWebhookUrl,
    bool HasStoreApiAccessToken,
    string? WhatsAppPhoneNumberId,
    bool HasWhatsAppAccessToken,
    bool IsActive,
    DateTime CreatedAt);
