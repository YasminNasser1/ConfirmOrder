using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Features.Bundles;

namespace ConfirmOrder.BLL.Features.Bundles;

public interface IBundleService
{
    IReadOnlyList<BundlePackageDefinitionDto> GetAvailableBundlePackages();

    Task<Result<TenantBundleSettingsDto>> GetCurrentTenantBundleSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<Result<TenantBundleSettingsDto>> SubscribeToBundleAsync(
        SubscribeBundleRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<TenantBundleSettingsDto>> UpdateAutomationSettingsAsync(
        UpdateBundleAutomationSettingsRequest request,
        CancellationToken cancellationToken = default);
}
