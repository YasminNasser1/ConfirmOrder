using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Constants;

namespace ConfirmOrder.DAL.Entities;

/// <summary>
/// Tracks multi-step WhatsApp conversations (e.g., awaiting cancellation reason after customer clicks Cancel).
/// </summary>
public class CustomerConversationState : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public string CustomerPhone { get; set; } = string.Empty;
    public bool IsAwaitingCancellationReason { get; set; }
    public DateTime ExpiresAt { get; set; }

    public Order Order { get; set; } = null!;

    public void Complete()
    {
        IsAwaitingCancellationReason = false;
        UpdatedAt = DateTime.UtcNow;
    }

    public static CustomerConversationState CreateAwaitingCancellationReason(
        Guid tenantId,
        Guid orderId,
        string normalizedPhone)
    {
        return new CustomerConversationState
        {
            TenantId = tenantId,
            OrderId = orderId,
            CustomerPhone = normalizedPhone,
            IsAwaitingCancellationReason = true,
            ExpiresAt = DateTime.UtcNow.AddHours(DomainDefaults.CancellationStateExpiryHours)
        };
    }
}
