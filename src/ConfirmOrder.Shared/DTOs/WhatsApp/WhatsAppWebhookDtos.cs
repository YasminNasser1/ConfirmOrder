namespace ConfirmOrder.Shared.DTOs.WhatsApp;

public record InboundWhatsAppSimulationRequest(
    Guid TenantId,
    string CustomerPhone,
    string? ButtonId,
    string? TextBody);

public record InboundWhatsAppMessage(
    Guid TenantId,
    string CustomerPhone,
    string? ButtonId = null,
    string? TextBody = null,
    string? ExternalMessageId = null);

public record BaileysInboundRequest(
    string CustomerPhone,
    string? ButtonId,
    string? TextBody,
    string? ExternalMessageId,
    Guid? TenantId = null);
