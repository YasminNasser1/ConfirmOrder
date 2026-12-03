namespace ConfirmOrder.Shared.Options;

public class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>
    /// "Mock" for local testing without external calls, "Baileys" for local QR gateway, or "Meta" for Meta WhatsApp Cloud API.
    /// </summary>
    public string Provider { get; set; } = "Mock";
    public string BaileysGatewayUrl { get; set; } = "http://localhost:3005";
    public string GraphApiVersion { get; set; } = "v21.0";
    public string DefaultPhoneNumberId { get; set; } = string.Empty;
    public string DefaultAccessToken { get; set; } = string.Empty;
    public string WebhookVerifyToken { get; set; } = "confirmorder_verify_token";

    // Meta Embedded Signup (Tech Provider)
    public string MetaAppId { get; set; } = string.Empty;
    public string MetaAppSecret { get; set; } = string.Empty;
    public string EmbeddedSignupConfigId { get; set; } = string.Empty;
}
