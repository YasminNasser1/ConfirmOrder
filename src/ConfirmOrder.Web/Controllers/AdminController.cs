using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.Admin;
using ConfirmOrder.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.Web.Controllers;

[Authorize(Roles = nameof(UserRole.SuperAdmin))]
public class AdminController : Controller
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? search, CancellationToken cancellationToken = default)
    {
        var result = await _adminService.GetDashboardAsync(search, cancellationToken);
        if (!result.IsSuccess)
        {
            TempData["Error"] = result.Error;
            return View(new AdminDashboardDto(new AdminDashboardSummaryDto(0, 0, 0, 0, 0), [], search));
        }

        return View(result.Value);
    }

    [HttpPost]
    public async Task<IActionResult> AddQuota(AddTenantQuotaRequest request, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "يرجى إدخال عدد رسائل صحيح.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _adminService.AddQuotaAsync(request, cancellationToken);
        if (result.IsSuccess)
            TempData["Success"] = $"تم إضافة +{request.AddedMessages} رسالة لرصيد التاجر بنجاح.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetUsage(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var result = await _adminService.ResetUsageAsync(tenantId, cancellationToken);
        if (result.IsSuccess)
            TempData["Success"] = "تم تصفير عداد الاستهلاك الشهري للتاجر بنجاح.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleStatus(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var result = await _adminService.ToggleTenantStatusAsync(tenantId, cancellationToken);
        if (result.IsSuccess)
            TempData["Success"] = "تم تحديث حالة حساب التاجر بنجاح.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Index));
    }
}
