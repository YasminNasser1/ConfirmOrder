using ConfirmOrder.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConfirmOrder.DAL.Configurations;

public class TenantIntegrationConfiguration : IEntityTypeConfiguration<TenantIntegration>
{
    public void Configure(EntityTypeBuilder<TenantIntegration> builder)
    {
        builder.Property(x => x.StoreUrl).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ApiKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.WebhookSecret).HasMaxLength(256).IsRequired();
        builder.Property(x => x.StoreSyncWebhookUrl).HasMaxLength(500);
        builder.Property(x => x.WhatsAppPhoneNumberId).HasMaxLength(100);

        builder.HasIndex(x => x.ApiKey).IsUnique();

        builder.HasOne(x => x.Tenant)
            .WithMany(t => t.Integrations)
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
