using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Integrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class IntegrationsController : ApiControllerBase
{
    private readonly IIntegrationService _integrationService;

    public IntegrationsController(IIntegrationService integrationService)
    {
        _integrationService = integrationService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] PaginationFilter filter,
        CancellationToken cancellationToken = default)
    {
        var result = await _integrationService.GetPagedForCurrentTenantAsync(filter, cancellationToken, BaseUrl);
        return ToActionResult(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateIntegrationRequest request, CancellationToken cancellationToken)
    {
        var result = await _integrationService.CreateAsync(request, cancellationToken, BaseUrl);
        if (!result.IsSuccess)
            return MapFailure(result);

        return CreatedAtAction(nameof(GetAll), new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateIntegrationRequest request, CancellationToken cancellationToken)
    {
        var result = await _integrationService.UpdateAsync(id, request, cancellationToken, BaseUrl);
        return ToActionResult(result);
    }

    [HttpPost("{id:guid}/rotate-keys")]
    public async Task<IActionResult> RotateKeys(Guid id, CancellationToken cancellationToken)
    {
        var result = await _integrationService.RotateKeysAsync(id, cancellationToken, BaseUrl);
        return ToActionResult(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _integrationService.DeleteAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("embedded-signup")]
    public async Task<IActionResult> CompleteEmbeddedSignup(
        [FromBody] EmbeddedSignupCallbackRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _integrationService.CompleteEmbeddedSignupAsync(request, cancellationToken, BaseUrl);
        return ToActionResult(result);
    }
}
