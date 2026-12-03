using System.Text.Json;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.WhatsApp;

namespace ConfirmOrder.BLL.Interfaces;

public interface IWhatsAppInboundService
{
    Task<Result> HandleInboundAsync(
        InboundWhatsAppMessage message,
        CancellationToken cancellationToken = default);

    Task<Result> HandleBaileysInboundAsync(
        BaileysInboundRequest request,
        CancellationToken cancellationToken = default);

    Task HandleMetaWebhookAsync(
        JsonElement payload,
        CancellationToken cancellationToken = default);
}
