using System.Text.Json;
using AutoMapper;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Integrations;
using ConfirmOrder.Shared.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConfirmOrder.BLL.Services;

public class IntegrationService : IIntegrationService
{
    private const string DefaultApiBaseUrl = "https://localhost:7227";

    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantProvider _tenantProvider;
    private readonly IMapper _mapper;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly WhatsAppOptions _whatsAppOptions;
    private readonly string _defaultBaseWebhookUrl;
    private readonly ILogger<IntegrationService> _logger;

    public IntegrationService(
        IUnitOfWork unitOfWork,
        ITenantProvider tenantProvider,
        IMapper mapper,
        IHttpClientFactory httpClientFactory,
        IOptions<WhatsAppOptions> whatsAppOptions,
        IConfiguration configuration,
        ILogger<IntegrationService> logger)
    {
        _unitOfWork = unitOfWork;
        _tenantProvider = tenantProvider;
        _mapper = mapper;
        _httpClientFactory = httpClientFactory;
        _whatsAppOptions = whatsAppOptions.Value;
        _defaultBaseWebhookUrl = configuration["ApiBaseUrl"] ?? DefaultApiBaseUrl;
        _logger = logger;
    }

    public async Task<Result<IntegrationResponse>> CreateAsync(
        CreateIntegrationRequest request,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        if (_tenantProvider.CurrentTenantId is not Guid tenantId)
            return Result<IntegrationResponse>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var integration = TenantIntegration.Create(
            tenantId,
            request.PlatformType,
            request.StoreUrl,
            request.StoreSyncWebhookUrl,
            request.StoreApiAccessToken,
            request.WhatsAppPhoneNumberId,
            request.WhatsAppAccessToken);

        await _unitOfWork.TenantIntegrations.AddAsync(integration, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created {PlatformType} integration {IntegrationId} for tenant {TenantId}",
            integration.PlatformType, integration.Id, tenantId);

        return Result<IntegrationResponse>.Success(MapToResponse(integration, baseWebhookUrl));
    }

    public async Task<Result<IReadOnlyList<IntegrationResponse>>> GetAllForCurrentTenantAsync(
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Result<IReadOnlyList<IntegrationResponse>>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var integrations = await _unitOfWork.TenantIntegrations.Query()
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var responses = integrations.Select(i => MapToResponse(i, baseWebhookUrl)).ToList();
        return Result<IReadOnlyList<IntegrationResponse>>.Success(responses);
    }

    public async Task<Result<PagedResult<IntegrationResponse>>> GetPagedForCurrentTenantAsync(
        PaginationFilter filter,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        if (_tenantProvider.CurrentTenantId is null)
            return Result<PagedResult<IntegrationResponse>>.Failure("Tenant context is missing.", ErrorCodes.TenantRequired);

        var query = ApplySearchFilter(_unitOfWork.TenantIntegrations.Query(), filter.Search);
        var totalCount = await query.CountAsync(cancellationToken);

        var integrations = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        var items = integrations.Select(i => MapToResponse(i, baseWebhookUrl)).ToList();

        return Result<PagedResult<IntegrationResponse>>.Success(new PagedResult<IntegrationResponse>
        {
            Items = items,
            PageNumber = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = totalCount
        });
    }

    public async Task<Result<IntegrationResponse>> UpdateAsync(
        Guid integrationId,
        UpdateIntegrationRequest request,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        var integration = await _unitOfWork.TenantIntegrations.GetByIdAsync(integrationId, cancellationToken);
        if (integration is null)
            return Result<IntegrationResponse>.Failure("Integration not found.", ErrorCodes.NotFound);

        integration.UpdateDetails(
            request.StoreUrl,
            request.StoreSyncWebhookUrl,
            request.StoreApiAccessToken,
            request.WhatsAppPhoneNumberId,
            request.WhatsAppAccessToken,
            request.IsActive,
            request.WebhookSecret);

        _unitOfWork.TenantIntegrations.Update(integration);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<IntegrationResponse>.Success(MapToResponse(integration, baseWebhookUrl));
    }

    public async Task<Result<IntegrationResponse>> RotateKeysAsync(
        Guid integrationId,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        var integration = await _unitOfWork.TenantIntegrations.GetByIdAsync(integrationId, cancellationToken);
        if (integration is null)
            return Result<IntegrationResponse>.Failure("Integration not found.", ErrorCodes.NotFound);

        integration.RotateCredentials();

        _unitOfWork.TenantIntegrations.Update(integration);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<IntegrationResponse>.Success(MapToResponse(integration, baseWebhookUrl));
    }

    public async Task<Result> DeleteAsync(Guid integrationId, CancellationToken cancellationToken = default)
    {
        var integration = await _unitOfWork.TenantIntegrations.GetByIdAsync(integrationId, cancellationToken);
        if (integration is null)
            return Result.Failure("المتجر غير موجود.", ErrorCodes.NotFound);

        var hasOrders = await _unitOfWork.Orders.AnyAsync(o => o.TenantIntegrationId == integrationId, cancellationToken);
        if (hasOrders)
            return Result.Failure("لا يمكن حذف متجر مرتبط بأوردرات مسجلة، يمكنك إيقافه من تعديل المتجر.");

        _unitOfWork.TenantIntegrations.Remove(integration);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted integration {IntegrationId} for tenant {TenantId}", integrationId, integration.TenantId);
        return Result.Success();
    }

    public async Task<Result<IntegrationResponse>> CompleteEmbeddedSignupAsync(
        EmbeddedSignupCallbackRequest request,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null)
    {
        var integration = await _unitOfWork.TenantIntegrations.GetByIdAsync(request.IntegrationId, cancellationToken);
        if (integration is null)
            return Result<IntegrationResponse>.Failure("Integration not found.", ErrorCodes.NotFound);

        var tokenResult = await ExchangeMetaAuthorizationCodeAsync(request.Code, cancellationToken);
        if (!tokenResult.IsSuccess)
            return Result<IntegrationResponse>.Failure(tokenResult.Error!, tokenResult.ErrorCode);

        integration.SetWhatsAppCredentials(request.PhoneNumberId, tokenResult.Value!);

        _unitOfWork.TenantIntegrations.Update(integration);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Completed Meta Embedded Signup for integration {IntegrationId}, PhoneNumberId {PhoneNumberId}",
            integration.Id, integration.WhatsAppPhoneNumberId);

        return Result<IntegrationResponse>.Success(MapToResponse(integration, baseWebhookUrl));
    }

    private static IQueryable<TenantIntegration> ApplySearchFilter(IQueryable<TenantIntegration> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = search.Trim();
        return query.Where(i =>
            i.StoreUrl.Contains(term) ||
            (i.WhatsAppPhoneNumberId != null && i.WhatsAppPhoneNumberId.Contains(term)) ||
            i.ApiKey.Contains(term));
    }

    private async Task<Result<string>> ExchangeMetaAuthorizationCodeAsync(string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_whatsAppOptions.MetaAppId) || string.IsNullOrWhiteSpace(_whatsAppOptions.MetaAppSecret))
            return Result<string>.Failure("Meta AppId/AppSecret is not configured on the server.", ErrorCodes.MetaNotConfigured);

        var client = _httpClientFactory.CreateClient();
        var tokenUrl = $"https://graph.facebook.com/{_whatsAppOptions.GraphApiVersion}/oauth/access_token" +
                       $"?client_id={Uri.EscapeDataString(_whatsAppOptions.MetaAppId)}" +
                       $"&client_secret={Uri.EscapeDataString(_whatsAppOptions.MetaAppSecret)}" +
                       $"&code={Uri.EscapeDataString(code)}";

        var response = await client.GetAsync(tokenUrl, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Meta Embedded Signup token exchange failed: {Response}", json);
            return Result<string>.Failure("Failed to exchange Meta authorization code.", ErrorCodes.MetaTokenError);
        }

        using var doc = JsonDocument.Parse(json);
        var accessToken = doc.RootElement.TryGetProperty("access_token", out var tokenProp) ? tokenProp.GetString() : null;

        return string.IsNullOrWhiteSpace(accessToken)
            ? Result<string>.Failure("Meta did not return an access token.", ErrorCodes.MetaTokenEmpty)
            : Result<string>.Success(accessToken);
    }

    private IntegrationResponse MapToResponse(TenantIntegration integration, string? baseWebhookUrl)
    {
        var effectiveBaseUrl = string.IsNullOrWhiteSpace(baseWebhookUrl) ? _defaultBaseWebhookUrl : baseWebhookUrl;
        return _mapper.Map<IntegrationResponse>(integration, opt => opt.Items["BaseWebhookUrl"] = effectiveBaseUrl);
    }
}
