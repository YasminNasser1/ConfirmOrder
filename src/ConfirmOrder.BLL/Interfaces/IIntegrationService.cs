using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Integrations;

namespace ConfirmOrder.BLL.Interfaces;

public interface IIntegrationService
{
    Task<Result<IntegrationResponse>> CreateAsync(CreateIntegrationRequest request, CancellationToken cancellationToken = default, string? baseWebhookUrl = null);
    Task<Result<IReadOnlyList<IntegrationResponse>>> GetAllForCurrentTenantAsync(CancellationToken cancellationToken = default, string? baseWebhookUrl = null);
    Task<Result<PagedResult<IntegrationResponse>>> GetPagedForCurrentTenantAsync(
        PaginationFilter filter,
        CancellationToken cancellationToken = default,
        string? baseWebhookUrl = null);
    Task<Result<IntegrationResponse>> UpdateAsync(Guid integrationId, UpdateIntegrationRequest request, CancellationToken cancellationToken = default, string? baseWebhookUrl = null);
    Task<Result<IntegrationResponse>> RotateKeysAsync(Guid integrationId, CancellationToken cancellationToken = default, string? baseWebhookUrl = null);
    Task<Result> DeleteAsync(Guid integrationId, CancellationToken cancellationToken = default);
    Task<Result<IntegrationResponse>> CompleteEmbeddedSignupAsync(EmbeddedSignupCallbackRequest request, CancellationToken cancellationToken = default, string? baseWebhookUrl = null);
}
