using System.Text;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.Web.Controllers;

[ApiController]
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[Route("api/[controller]")]
public class WebhooksController : ControllerBase
{
    private readonly IOrderIngestionService _orderIngestionService;

    public WebhooksController(IOrderIngestionService orderIngestionService)
    {
        _orderIngestionService = orderIngestionService;
    }

    [HttpPost("{tenantId:guid}/{platform}")]
    public async Task<IActionResult> ReceiveOrderWebhook(
        Guid tenantId,
        string platform,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<PlatformType>(platform, ignoreCase: true, out var platformType))
            return BadRequest(new { error = $"Unsupported platform '{platform}'." });

        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var headers = Request.Headers.ToDictionary(
            h => h.Key,
            h => h.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);

        var request = new WebhookIngestionRequest(tenantId, platformType, rawBody, headers);
        var result = await _orderIngestionService.IngestWebhookAsync(request, cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error, code = result.ErrorCode });
    }
}
