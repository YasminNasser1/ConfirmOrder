using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.DAL.Repositories;
using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Auth;
using ConfirmOrder.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ConfirmOrder.BLL.Services;

public class AuthService : IAuthService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator,
        ILogger<AuthService> logger)
    {
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _logger = logger;
    }

    public async Task<Result<AuthResponse>> RegisterTenantAsync(RegisterTenantRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);

        if (await IsEmailTakenAsync(normalizedEmail, cancellationToken))
            return Result<AuthResponse>.Failure("An account with this email already exists.", ErrorCodes.EmailExists);

        var tenant = Tenant.CreateTrial(request.StoreName, request.BrandName, normalizedEmail, request.Phone);

        var user = new User
        {
            TenantId = tenant.Id,
            FullName = request.OwnerFullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Role = UserRole.TenantOwner,
            IsActive = true
        };

        await _unitOfWork.Tenants.AddAsync(tenant, cancellationToken);
        await _unitOfWork.Users.AddAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Registered new tenant {TenantId} ({BrandName}) for owner {Email}",
            tenant.Id, tenant.BrandName, user.Email);

        return Result<AuthResponse>.Success(_jwtTokenGenerator.GenerateToken(user));
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);

        var user = await _unitOfWork.Users.Query()
            .Include(u => u.Tenant)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for email {Email}", normalizedEmail);
            return Result<AuthResponse>.Failure("Invalid email or password.", ErrorCodes.InvalidCredentials);
        }

        if (!user.IsActive)
            return Result<AuthResponse>.Failure("This user account is deactivated.", ErrorCodes.UserInactive);

        if (user.Tenant is { IsActive: false })
            return Result<AuthResponse>.Failure("This store subscription is currently inactive.", ErrorCodes.TenantInactive);

        return Result<AuthResponse>.Success(_jwtTokenGenerator.GenerateToken(user));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private async Task<bool> IsEmailTakenAsync(string normalizedEmail, CancellationToken cancellationToken)
        => await _unitOfWork.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken)
        || await _unitOfWork.Tenants.AnyAsync(t => t.OwnerEmail == normalizedEmail, cancellationToken);
}
