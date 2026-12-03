using ConfirmOrder.Shared.Common;

namespace ConfirmOrder.DAL.Entities;

public class OrderItem : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? Variant { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }

    public Order Order { get; set; } = null!;
}
