using ConfirmOrder.BLL.Features.Bundles;
using ConfirmOrder.Shared.Features.Bundles;
using ConfirmOrder.Shared.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.Web.Controllers;

[Authorize]
public class BundlesController : Controller
{
    private readonly IBundleService _bundleService;
    private readonly FeatureFlagsOptions _featureFlags;

    public BundlesController(
        IBundleService bundleService,
        IOptions<FeatureFlagsOptions> featureFlags)
    {
        _bundleService = bundleService;
        _featureFlags = featureFlags.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableBundles)
            return NotFound();

        var settingsResult = await _bundleService.GetCurrentTenantBundleSettingsAsync(cancellationToken);
        if (!settingsResult.IsSuccess)
            return RedirectToAction("Index", "Dashboard");

        ViewBag.Packages = _bundleService.GetAvailableBundlePackages();
        return View(settingsResult.Value);
    }

    [HttpPost]
    public async Task<IActionResult> Subscribe(SubscribeBundleRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableBundles)
            return NotFound();

        var result = await _bundleService.SubscribeToBundleAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            TempData["Error"] = result.Error;
        }
        else
        {
            TempData["Success"] = $"تم تفعيل الباقة بنجاح وإضافة {request.MessagesCount:N0} نقطة رصيد لحساب متجرك!";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateSettings(UpdateBundleAutomationSettingsRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableBundles)
            return NotFound();

        var result = await _bundleService.UpdateAutomationSettingsAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            TempData["Error"] = result.Error;
        }
        else
        {
            TempData["Success"] = "تم حفظ إعدادات الأتمتة والدفع المسبق ومكالمات الذكاء الاصطناعي بنجاح!";
        }

        return RedirectToAction(nameof(Index));
    }
}
