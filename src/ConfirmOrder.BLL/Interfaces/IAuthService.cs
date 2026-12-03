using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.DTOs.Auth;

namespace ConfirmOrder.BLL.Interfaces;

public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterTenantAsync(RegisterTenantRequest request, CancellationToken cancellationToken = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
}
