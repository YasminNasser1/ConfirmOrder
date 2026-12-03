using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class User : BaseEntity
{
    public Guid? TenantId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.TenantOwner;
    public bool IsActive { get; set; } = true;

    public Tenant? Tenant { get; set; }
}
