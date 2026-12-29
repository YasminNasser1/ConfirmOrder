using System.Text.Json;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.WhatsApp;
using ConfirmOrder.Shared.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.Web.Controllers;

[ApiController]
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[Route("api/whatsapp")]
public class WhatsAppWebhookController : ControllerBase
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

    [HttpPost("baileys-inbound")]
    public async Task<IActionResult> BaileysInbound([FromBody] BaileysInboundRequest request, CancellationToken cancellationToken)
    {
        var result = await _inboundService.HandleBaileysInboundAsync(request, cancellationToken);
        return result.IsSuccess
            ? Ok(new { message = "Baileys inbound processed." })
            : BadRequest(new { error = result.Error });
    }
}
