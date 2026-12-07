using ConfirmOrder.BLL.Features.PrepaidCheckout;
using ConfirmOrder.Shared.Features.PrepaidCheckout;
using ConfirmOrder.Shared.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.Web.Controllers;

[AllowAnonymous]
public class CheckoutController : Controller
{
    private readonly IPrepaidOfferService _prepaidOfferService;
    private readonly FeatureFlagsOptions _featureFlags;

    public CheckoutController(
        IPrepaidOfferService prepaidOfferService,
        IOptions<FeatureFlagsOptions> featureFlags)
    {
        _prepaidOfferService = prepaidOfferService;
        _featureFlags = featureFlags.Value;
    }

    [HttpGet("Checkout/Pay/{id:guid}")]
    public async Task<IActionResult> Pay(Guid id, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnablePrepaidCheckout)
            return NotFound();

        var result = await _prepaidOfferService.GetCheckoutOrderDetailsAsync(id, cancellationToken);
        if (!result.IsSuccess)
            return NotFound();

        return View(result.Value);
    }

    [HttpPost("Checkout/CompletePayment")]
    public async Task<IActionResult> CompletePayment(ProcessPrepaidPaymentRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnablePrepaidCheckout)
            return NotFound();

        var result = await _prepaidOfferService.CompletePaymentAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            TempData["Error"] = result.Error;
        }
        else
        {
            TempData["Success"] = $"تم الدفع بنجاح بمبلغ {result.Value!.PaidAmount:0.00} {result.Value.Currency} (رقم العملية: {result.Value.TransactionId})!";
        }

        return RedirectToAction(nameof(Pay), new { id = request.OrderId });
    }
}
