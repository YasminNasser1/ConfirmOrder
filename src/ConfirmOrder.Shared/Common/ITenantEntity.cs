namespace ConfirmOrder.Shared.Common;

/// <summary>
/// Marker interface for all entities scoped to a specific merchant (Tenant).
/// </summary>
public interface ITenantEntity
{
    Guid TenantId { get; set; }
}
