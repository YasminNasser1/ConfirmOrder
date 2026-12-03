using ConfirmOrder.Shared.Common;
using ConfirmOrder.Shared.Enums;

namespace ConfirmOrder.DAL.Entities;

public class OrderStatusHistory : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public OrderStatus FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public string ChangedBy { get; set; } = "System";

    public Order Order { get; set; } = null!;
}
