using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class OrdersController : ApiControllerBase
{
    private readonly IOrderQueryService _orderQueryService;

    public OrdersController(IOrderQueryService orderQueryService)
    {
        _orderQueryService = orderQueryService;
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        var result = await _orderQueryService.GetDashboardStatsAsync(cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet]
    public async Task<IActionResult> GetOrders(
        [FromQuery] OrderQueryParameters filter,
        CancellationToken cancellationToken = default)
    {
        var result = await _orderQueryService.GetOrdersPagedAsync(filter, cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken cancellationToken)
    {
        var result = await _orderQueryService.GetOrderDetailsAsync(id, cancellationToken);
        return ToActionResult(result);
    }
}
