using ConfirmOrder.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConfirmOrder.DAL.Configurations;

public class VoiceCallLogConfiguration : IEntityTypeConfiguration<VoiceCallLog>
{
    public void Configure(EntityTypeBuilder<VoiceCallLog> builder)
    {
        builder.Property(x => x.CustomerPhone).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ExternalCallId).HasMaxLength(150);
        builder.Property(x => x.Transcript).HasMaxLength(4000);
        builder.Property(x => x.CustomerDecisionNote).HasMaxLength(1000);

        builder.HasIndex(x => new { x.TenantId, x.OrderId, x.CreatedAt });

        builder.HasOne(x => x.Order)
            .WithMany(o => o.VoiceCallLogs)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
