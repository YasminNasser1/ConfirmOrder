using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.DTOs.Auth;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace ConfirmOrder.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;
    private readonly IWebCookieAuthService _cookieAuthService;

    public AccountController(IAuthService authService, IWebCookieAuthService cookieAuthService)
    {
        _authService = authService;
        _cookieAuthService = cookieAuthService;
    }

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    public async Task<IActionResult> Login(LoginRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _authService.LoginAsync(model, cancellationToken);
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        await _cookieAuthService.SignInAsync(HttpContext, result.Value!);
        return result.Value!.Role == UserRole.SuperAdmin
            ? RedirectToAction("Index", "Admin")
            : RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    public async Task<IActionResult> Register(RegisterTenantRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _authService.RegisterTenantAsync(model, cancellationToken);
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        await _cookieAuthService.SignInAsync(HttpContext, result.Value!);
        return result.Value!.Role == UserRole.SuperAdmin
            ? RedirectToAction("Index", "Admin")
            : RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _cookieAuthService.SignOutAsync(HttpContext);
        return RedirectToAction(nameof(Login));
    }
}
