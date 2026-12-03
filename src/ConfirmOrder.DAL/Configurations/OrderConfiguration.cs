using ConfirmOrder.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConfirmOrder.DAL.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(x => x.ExternalOrderId).HasMaxLength(150).IsRequired();
        builder.Property(x => x.OrderNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CustomerPhone).HasMaxLength(30).IsRequired();
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.PrepaidDiscountPercent).HasPrecision(5, 2);
        builder.Property(x => x.DiscountedTotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.PaymentCheckoutUrl).HasMaxLength(500);
        builder.Property(x => x.PaymentTransactionId).HasMaxLength(150);
        builder.Property(x => x.Currency).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CancellationReason).HasMaxLength(1000);
        builder.Property(x => x.CustomerNotes).HasMaxLength(1000);

        // Idempotency: prevent duplicate order creation from retried webhooks
        builder.HasIndex(x => new { x.TenantId, x.PlatformType, x.ExternalOrderId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.CustomerPhone, x.CreatedAt });

        builder.HasOne(x => x.Tenant)
            .WithMany(t => t.Orders)
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.TenantIntegration)
            .WithMany(i => i.Orders)
            .HasForeignKey(x => x.TenantIntegrationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
