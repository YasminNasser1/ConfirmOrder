using ConfirmOrder.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConfirmOrder.DAL.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.BrandName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.OwnerEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.OwnerPhone).HasMaxLength(30).IsRequired();
        builder.Property(x => x.PrepaidDiscountPercent).HasPrecision(5, 2);

        builder.HasIndex(x => x.OwnerEmail).IsUnique();
    }
}
