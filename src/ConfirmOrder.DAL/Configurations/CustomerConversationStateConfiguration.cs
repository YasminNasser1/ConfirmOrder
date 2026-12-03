using ConfirmOrder.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConfirmOrder.DAL.Configurations;

public class CustomerConversationStateConfiguration : IEntityTypeConfiguration<CustomerConversationState>
{
    public void Configure(EntityTypeBuilder<CustomerConversationState> builder)
    {
        builder.Property(x => x.CustomerPhone).HasMaxLength(30).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.CustomerPhone });

        builder.HasOne(x => x.Order)
            .WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
