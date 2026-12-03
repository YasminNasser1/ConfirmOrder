using System.Text.Json;
using ConfirmOrder.BLL.Helpers;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.BLL.Webhooks.Parsers;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Orders;
using ConfirmOrder.Shared.Enums;
using ConfirmOrder.Shared.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services;

public class OrderIngestionService : IOrderIngestionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;
    private readonly IWebhookParserFactory _parserFactory;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<OrderIngestionService> _logger;

    public OrderIngestionService(
        IUnitOfWork unitOfWork,
        ITenantProvider tenantProvider,
        IWebhookParserFactory parserFactory,
        IPublishEndpoint publishEndpoint,
        ILogger<OrderIngestionService> logger)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
        _parserFactory = parserFactory;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task<Result<IngestOrderResultDto>> IngestWebhookAsync(
        WebhookIngestionRequest request,
        CancellationToken cancellationToken = default)
    {
        var (tenantId, platform, rawBody, headers) = request;
        _tenantProvider.SetTenant(tenantId);

        var validationResult = await ValidateTenantAndIntegrationAsync(tenantId, platform, cancellationToken);
        if (!validationResult.IsSuccess)
            return Result<IngestOrderResultDto>.Failure(validationResult.Error!, validationResult.ErrorCode);

        var integration = validationResult.Value!;

        var parseResult = VerifyAndParsePayload(platform, rawBody, headers, integration, tenantId);
        if (!parseResult.IsSuccess)
            return Result<IngestOrderResultDto>.Failure(parseResult.Error!, parseResult.ErrorCode);

        var parsed = parseResult.Value!;

        var existingOrder = await FindExistingOrderAsync(platform, parsed.ExternalOrderId, cancellationToken);
        if (existingOrder is not null)
        {
            _logger.LogInformation("Duplicate webhook ignored for order {OrderNumber} (Tenant {TenantId}).",
                existingOrder.OrderNumber, tenantId);
            return Result<IngestOrderResultDto>.Success(new IngestOrderResultDto(
                existingOrder.Id, existingOrder.OrderNumber, existingOrder.Status, IsDuplicate: true));
        }

        var order = CreateOrderFromParsedDto(tenantId, integration.Id, platform, parsed, rawBody);

        await _unitOfWork.Orders.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _publishEndpoint.Publish(new OrderCreatedEvent(order.Id, order.TenantId), cancellationToken);

        _logger.LogInformation("Ingested order {OrderNumber} ({OrderId}) for tenant {TenantId} via {Platform} and queued for WhatsApp.",
            order.OrderNumber, order.Id, tenantId, platform);

        return Result<IngestOrderResultDto>.Success(new IngestOrderResultDto(
            order.Id, order.OrderNumber, order.Status, IsDuplicate: false));
    }

    public async Task<Result<IngestOrderResultDto>> SimulateOrderForCurrentTenantAsync(
        SimulateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_tenantProvider.CurrentTenantId is not Guid tenantId)
            return Result<IngestOrderResultDto>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var integration = await _unitOfWork.TenantIntegrations.Query()
            .FirstOrDefaultAsync(i => i.IsActive, cancellationToken);

        if (integration is null)
            return Result<IngestOrderResultDto>.Failure(
                "يرجى إضافة متجر أولاً من صفحة 'إعدادات الربط' قبل تجربة إرسال أوردر.",
                ErrorCodes.NoActiveIntegration);

        var (payload, headers) = BuildSimulatedWebhookPayload(request, integration);

        return await IngestWebhookAsync(
            new WebhookIngestionRequest(tenantId, integration.PlatformType, payload, headers),
            cancellationToken);
    }

    private async Task<Result<TenantIntegration>> ValidateTenantAndIntegrationAsync(
        Guid tenantId,
        PlatformType platform,
        CancellationToken cancellationToken)
    {
        var tenant = await _unitOfWork.Tenants.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null || !tenant.IsActive)
        {
            _logger.LogWarning("Webhook rejected: Tenant {TenantId} not found or inactive.", tenantId);
            return Result<TenantIntegration>.Failure("Tenant not found or inactive.", ErrorCodes.TenantInactive);
        }

        if (tenant.HasExceededMonthlyQuota())
        {
            _logger.LogWarning("Webhook rejected: Tenant {TenantId} exceeded monthly quota ({Quota}).",
                tenantId, tenant.MonthlyMessageQuota);
            return Result<TenantIntegration>.Failure("Monthly message quota exceeded.", ErrorCodes.QuotaExceeded);
        }

        var integration = await _unitOfWork.TenantIntegrations.Query()
            .FirstOrDefaultAsync(i => i.PlatformType == platform && i.IsActive, cancellationToken);

        if (integration is null)
        {
            _logger.LogWarning("Webhook rejected: No active {Platform} integration for tenant {TenantId}.",
                platform, tenantId);
            return Result<TenantIntegration>.Failure($"Active {platform} integration not found.", ErrorCodes.IntegrationNotFound);
        }

        return Result<TenantIntegration>.Success(integration);
    }

    private Result<ParsedOrderDto> VerifyAndParsePayload(
        PlatformType platform,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        TenantIntegration integration,
        Guid tenantId)
    {
        var parser = _parserFactory.GetParser(platform);
        if (parser is null)
            return Result<ParsedOrderDto>.Failure($"Platform {platform} is not supported.", ErrorCodes.UnsupportedPlatform);

        if (!parser.VerifySignature(rawBody, headers, integration.WebhookSecret, integration.ApiKey))
        {
            _logger.LogWarning("Webhook signature verification failed for tenant {TenantId} on {Platform}.",
                tenantId, platform);
            return Result<ParsedOrderDto>.Failure("Invalid webhook signature or API key.", ErrorCodes.Unauthorized);
        }

        var parsedResult = parser.Parse(rawBody);
        if (!parsedResult.IsSuccess)
        {
            _logger.LogWarning("Webhook parse failed for tenant {TenantId} on {Platform}: {Error}. Payload: {Payload}",
                tenantId, platform, parsedResult.Error, rawBody);
        }

        return parsedResult;
    }

    private Task<Order?> FindExistingOrderAsync(PlatformType platform, string externalOrderId, CancellationToken cancellationToken)
        => _unitOfWork.Orders.FirstOrDefaultAsync(
            o => o.PlatformType == platform && o.ExternalOrderId == externalOrderId,
            cancellationToken);

    private static Order CreateOrderFromParsedDto(
        Guid tenantId,
        Guid integrationId,
        PlatformType platform,
        ParsedOrderDto parsed,
        string rawBody)
    {
        var order = new Order
        {
            TenantId = tenantId,
            TenantIntegrationId = integrationId,
            ExternalOrderId = parsed.ExternalOrderId,
            OrderNumber = parsed.OrderNumber,
            PlatformType = platform,
            CustomerName = parsed.CustomerName,
            CustomerPhone = PhoneNormalizer.Normalize(parsed.CustomerPhone),
            TotalAmount = parsed.TotalAmount,
            Currency = parsed.Currency,
            Status = OrderStatus.Pending,
            CustomerNotes = parsed.CustomerNotes,
            RawPayload = rawBody
        };

        foreach (var item in parsed.Items)
        {
            order.Items.Add(new OrderItem
            {
                TenantId = tenantId,
                OrderId = order.Id,
                ProductName = item.ProductName,
                Variant = item.Variant,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            });
        }

        order.StatusHistories.Add(order.CreateHistory(
            OrderStatus.Pending,
            OrderStatus.Pending,
            "Webhook",
            $"Order ingested from {platform}"));

        return order;
    }

    private static (string Payload, Dictionary<string, string> Headers) BuildSimulatedWebhookPayload(
        SimulateOrderRequest request,
        TenantIntegration integration)
    {
        var orderNum = Random.Shared.Next(1000, 9999).ToString();
        var name = string.IsNullOrWhiteSpace(request.CustomerName) ? "عميل تجريبي" : request.CustomerName.Trim();
        var phone = string.IsNullOrWhiteSpace(request.CustomerPhone) ? "01099887766" : request.CustomerPhone.Trim();
        var product = string.IsNullOrWhiteSpace(request.ProductName) ? "Knitted Blouse - Baby Pink" : request.ProductName.Trim();
        var amount = request.TotalAmount is > 0 ? request.TotalAmount.Value : 879.00m;

        if (integration.PlatformType == PlatformType.EasyOrder)
        {
            var payload = JsonSerializer.Serialize(new
            {
                id = $"eo-{orderNum}",
                short_id = orderNum,
                full_name = name,
                phone,
                total_cost = amount,
                cart_items = new[]
                {
                    new { product_name = product, variant_name = "S/M", quantity = 1, price = amount }
                }
            });

            return (payload, new Dictionary<string, string> { ["secret"] = integration.WebhookSecret });
        }

        var customPayload = JsonSerializer.Serialize(new
        {
            externalOrderId = $"ORD-{orderNum}",
            orderNumber = orderNum,
            customerName = name,
            customerPhone = phone,
            totalAmount = amount,
            currency = DomainDefaults.DefaultCurrency,
            items = new[]
            {
                new { productName = product, variant = "S/M", quantity = 1, unitPrice = amount }
            }
        });

        return (customPayload, new Dictionary<string, string> { ["X-Api-Key"] = integration.ApiKey });
    }
}
