using ConfirmOrder.BLL.Features.VoiceFallback;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Integrations;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.DTOs.WhatsApp;
using ConfirmOrder.Shared.Features.VoiceFallback;
using ConfirmOrder.Shared.Options;
using ConfirmOrder.Web.Models.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private const string InvalidModelErrorMessage = "يرجى التأكد من صحة البيانات المدخلة.";

    private readonly IOrderQueryService _orderQueryService;
    private readonly IIntegrationService _integrationService;
    private readonly IOrderIngestionService _orderIngestionService;
    private readonly IWhatsAppInboundService _whatsAppInboundService;
    private readonly IWhatsAppGatewayClient _whatsAppGatewayClient;
    private readonly IVoiceFallbackService _voiceFallbackService;
    private readonly ITenantProvider _tenantProvider;
    private readonly WhatsAppOptions _whatsAppOptions;
    private readonly FeatureFlagsOptions _featureFlags;

    public DashboardController(
        IOrderQueryService orderQueryService,
        IIntegrationService integrationService,
        IOrderIngestionService orderIngestionService,
        IWhatsAppInboundService whatsAppInboundService,
        IWhatsAppGatewayClient whatsAppGatewayClient,
        IVoiceFallbackService voiceFallbackService,
        ITenantProvider tenantProvider,
        IOptions<WhatsAppOptions> whatsAppOptions,
        IOptions<FeatureFlagsOptions> featureFlags)
    {
        _orderQueryService = orderQueryService;
        _integrationService = integrationService;
        _orderIngestionService = orderIngestionService;
        _whatsAppInboundService = whatsAppInboundService;
        _whatsAppGatewayClient = whatsAppGatewayClient;
        _voiceFallbackService = voiceFallbackService;
        _tenantProvider = tenantProvider;
        _whatsAppOptions = whatsAppOptions.Value;
        _featureFlags = featureFlags.Value;
    }

    public async Task<IActionResult> Index([FromQuery] OrderQueryParameters filter, CancellationToken cancellationToken = default)
    {
        var statsResult = await _orderQueryService.GetDashboardStatsAsync(cancellationToken);
        var ordersResult = await _orderQueryService.GetOrdersPagedAsync(filter, cancellationToken);

        var viewModel = new DashboardIndexViewModel
        {
            Stats = statsResult.Value,
            SelectedStatus = filter.Status,
            SearchQuery = filter.Search,
            RecentOrders = ordersResult.Value ?? new PagedResult<OrderListItemDto>()
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Orders([FromQuery] OrderQueryParameters filter, CancellationToken cancellationToken = default)
    {
        var ordersResult = await _orderQueryService.GetOrdersPagedAsync(filter, cancellationToken);

        var viewModel = new OrdersListViewModel
        {
            SelectedStatus = filter.Status,
            SearchQuery = filter.Search,
            Orders = ordersResult.Value ?? new PagedResult<OrderListItemDto>()
        };

        return View(viewModel);
    }

    public async Task<IActionResult> OrderDetails(Guid id, CancellationToken cancellationToken)
    {
        var result = await _orderQueryService.GetOrderDetailsAsync(id, cancellationToken);
        return result.IsSuccess ? View(result.Value) : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> Integrations([FromQuery] PaginationFilter filter, CancellationToken cancellationToken = default)
    {
        var result = await _integrationService.GetPagedForCurrentTenantAsync(filter, cancellationToken);

        var viewModel = new IntegrationsViewModel
        {
            Integrations = result.Value ?? new PagedResult<IntegrationResponse>(),
            SearchQuery = filter.Search,
            MetaAppId = _whatsAppOptions.MetaAppId ?? string.Empty,
            EmbeddedSignupConfigId = _whatsAppOptions.EmbeddedSignupConfigId ?? string.Empty
        };

        return View(viewModel);
    }

    [HttpPost]
    public async Task<IActionResult> CreateIntegration(CreateIntegrationRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            SetErrorNotification(InvalidModelErrorMessage);
            return RedirectToAction(nameof(Integrations));
        }

        var result = await _integrationService.CreateAsync(model, cancellationToken);
        SetNotificationFromResult(result, "تم إضافة المتجر وتوليد مفاتيح الربط بنجاح.");

        return RedirectToAction(nameof(Integrations));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateIntegration(Guid id, UpdateIntegrationRequest model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            SetErrorNotification(InvalidModelErrorMessage);
            return RedirectToAction(nameof(Integrations));
        }

        var result = await _integrationService.UpdateAsync(id, model, cancellationToken);
        SetNotificationFromResult(result, "تم حفظ تعديلات الربط بنجاح.");

        return RedirectToAction(nameof(Integrations));
    }

    [HttpPost]
    public async Task<IActionResult> RotateKeys(Guid id, CancellationToken cancellationToken)
    {
        var result = await _integrationService.RotateKeysAsync(id, cancellationToken);
        SetNotificationFromResult(result, "تم تحديث مفاتيح الربط (API Key & Secret) بنجاح.");

        return RedirectToAction(nameof(Integrations));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteIntegration(Guid id, CancellationToken cancellationToken)
    {
        var result = await _integrationService.DeleteAsync(id, cancellationToken);
        SetNotificationFromResult(result, "تم حذف المتجر بنجاح.");

        return RedirectToAction(nameof(Integrations));
    }

    [HttpPost]
    public async Task<IActionResult> EmbeddedSignupCallback([FromBody] EmbeddedSignupCallbackRequest model, CancellationToken cancellationToken)
    {
        var result = await _integrationService.CompleteEmbeddedSignupAsync(model, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    [HttpPost]
    public async Task<IActionResult> SimulateNewOrder(SimulateOrderRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableSimulationTools)
            return NotFound();

        var result = await _orderIngestionService.SimulateOrderForCurrentTenantAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            SetErrorNotification(result.Error);
            return RedirectToAction(result.ErrorCode == ErrorCodes.NoActiveIntegration ? nameof(Integrations) : nameof(Orders));
        }

        SetSuccessNotification($"تم استقبال الأوردر التجريبي رقم #{result.Value!.OrderNumber} وإرسال رسالة تأكيد الواتساب للعميل بنجاح!");
        return RedirectToAction(nameof(OrderDetails), new { id = result.Value.OrderId });
    }

    [HttpPost]
    public async Task<IActionResult> SimulateCustomerAction(SimulateCustomerActionRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableSimulationTools)
            return NotFound();

        if (_tenantProvider.CurrentTenantId is not Guid tenantId)
            return RedirectToAction(nameof(Orders));

        var message = new InboundWhatsAppMessage(
            tenantId,
            request.CustomerPhone,
            request.ButtonId,
            request.TextBody,
            $"web_sim_{Guid.NewGuid():N}");

        var result = await _whatsAppInboundService.HandleInboundAsync(message, cancellationToken);
        SetNotificationFromResult(result, "تم محاكاة رد العميل عبر الواتساب وتحديث حالة الطلب!");

        return RedirectToAction(nameof(OrderDetails), new { id = request.OrderId });
    }

    [HttpPost]
    public async Task<IActionResult> TriggerAiVoiceCall(TriggerVoiceFallbackRequest request, CancellationToken cancellationToken)
    {
        if (!_featureFlags.EnableVoiceFallback)
            return NotFound();

        var result = await _voiceFallbackService.ExecuteVoiceFallbackAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            SetErrorNotification(result.Error);
            if (result.ErrorCode == ErrorCodes.FeatureNotInBundle)
                return RedirectToAction("Index", "Bundles");
        }
        else
        {
            SetSuccessNotification("تم إجراء مكالمة الذكاء الاصطناعي الصوتية وتسجيل رد العميل وتحديث حالة الطلب بنجاح! 📞🤖");
        }

        return RedirectToAction(nameof(OrderDetails), new { id = request.OrderId });
    }

    [HttpGet]
    public async Task<IActionResult> WhatsAppQrStatus(CancellationToken cancellationToken)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Unauthorized(new { state = "unauthorized", error = "Tenant context is missing." });

        var result = await _whatsAppGatewayClient.GetSessionStatusJsonAsync(cancellationToken);
        return result.IsSuccess
            ? Content(result.Value!, "application/json")
            : StatusCode(503, new { state = "gateway_offline", error = result.Error });
    }

    [HttpPost]
    public async Task<IActionResult> WhatsAppQrLogout(CancellationToken cancellationToken)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Unauthorized(new { error = "Tenant context is missing." });

        var result = await _whatsAppGatewayClient.LogoutSessionJsonAsync(cancellationToken);
        return result.IsSuccess
            ? Content(result.Value!, "application/json")
            : StatusCode(503, new { error = result.Error });
    }

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [HttpPost]
    public async Task<IActionResult> BaileysInbound([FromBody] BaileysInboundRequest request, CancellationToken cancellationToken)
    {
        var result = await _whatsAppInboundService.HandleBaileysInboundAsync(request, cancellationToken);
        return result.IsSuccess
            ? Ok(new { message = "Baileys inbound processed." })
            : BadRequest(new { error = result.Error });
    }

    private void SetNotificationFromResult(Result result, string successMessage)
    {
        if (result.IsSuccess)
            SetSuccessNotification(successMessage);
        else
            SetErrorNotification(result.Error);
    }

    private void SetSuccessNotification(string message) => TempData["Success"] = message;

    private void SetErrorNotification(string? message) => TempData["Error"] = message;
}
