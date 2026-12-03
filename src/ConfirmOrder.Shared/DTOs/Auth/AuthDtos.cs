using System.ComponentModel.DataAnnotations;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.Shared.DTOs.Auth;

public record RegisterTenantRequest(
    [Required, MaxLength(200)] string StoreName,
    [Required, MaxLength(200)] string BrandName,
    [Required, MaxLength(200)] string OwnerFullName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(30)] string Phone,
    [Required, MinLength(6)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record AuthResponse(
    string Token,
    DateTime ExpiresAt,
    Guid UserId,
    Guid? TenantId,
    string FullName,
    string Email,
    UserRole Role);
