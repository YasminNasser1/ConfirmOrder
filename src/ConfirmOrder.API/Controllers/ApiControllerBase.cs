using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.API.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected string BaseUrl => $"{Request.Scheme}://{Request.Host}";

    protected IActionResult ToActionResult(Result result)
        => result.IsSuccess ? Ok() : MapFailure(result);

    protected IActionResult ToActionResult<T>(Result<T> result)
        => result.IsSuccess ? Ok(result.Value) : MapFailure(result);

    protected IActionResult MapFailure(Result result)
    {
        var payload = new { error = result.Error, code = result.ErrorCode };

        return result.ErrorCode switch
        {
            ErrorCodes.Unauthorized or ErrorCodes.InvalidCredentials => Unauthorized(payload),
            ErrorCodes.NotFound or ErrorCodes.OrderNotFound or ErrorCodes.IntegrationNotFound or ErrorCodes.TenantInactive => NotFound(payload),
            _ => BadRequest(payload)
        };
    }
}
