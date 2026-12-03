using System.Text.Json;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.WhatsApp;
using ConfirmOrder.Shared.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.API.Controllers;

[Route("api/whatsapp")]
public class WhatsAppWebhookController : ApiControllerBase
{
    private readonly IWhatsAppInboundService _inboundService;
    private readonly WhatsAppOptions _whatsAppOptions;

    public WhatsAppWebhookController(
        IWhatsAppInboundService inboundService,
        IOptions<WhatsAppOptions> whatsAppOptions)
    {
        _inboundService = inboundService;
        _whatsAppOptions = whatsAppOptions.Value;
    }

    [HttpGet("webhook")]
    public IActionResult VerifyWebhook(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? token,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        if (mode == "subscribe" && token == _whatsAppOptions.WebhookVerifyToken)
            return Ok(challenge);

        return Unauthorized();
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> ReceiveMetaWebhook([FromBody] JsonElement payload, CancellationToken cancellationToken)
    {
        await _inboundService.HandleMetaWebhookAsync(payload, cancellationToken);
        return Ok();
    }

    [HttpPost("simulate")]
    public async Task<IActionResult> SimulateInbound(
        [FromBody] InboundWhatsAppSimulationRequest request,
        CancellationToken cancellationToken)
    {
        var message = new InboundWhatsAppMessage(
            request.TenantId,
            request.CustomerPhone,
            request.ButtonId,
            request.TextBody,
            $"sim_{Guid.NewGuid():N}");

        var result = await _inboundService.HandleInboundAsync(message, cancellationToken);
        if (!result.IsSuccess)
            return MapFailure(result);

        return Ok(new { message = "Inbound WhatsApp action processed successfully." });
    }

    [HttpPost("baileys-inbound")]
    public async Task<IActionResult> BaileysInbound(
        [FromBody] BaileysInboundRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _inboundService.HandleBaileysInboundAsync(request, cancellationToken);
        if (!result.IsSuccess)
            return MapFailure(result);

        return Ok(new { message = "Baileys inbound processed." });
    }
}
