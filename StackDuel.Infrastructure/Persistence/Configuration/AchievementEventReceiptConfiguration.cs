using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StackDuel.Infrastructure.Persistence.Configuration;

internal sealed class AchievementEventReceiptConfiguration : IEntityTypeConfiguration<AchievementEventReceipt>
{
    public void Configure(EntityTypeBuilder<AchievementEventReceipt> builder)
    {
        builder.ToTable("achievement_event_receipts");
        builder.HasKey(receipt => receipt.OutboxMessageId).HasName("PK_achievement_event_receipts");
        builder.Property(receipt => receipt.OutboxMessageId).HasColumnName("outbox_message_id").ValueGeneratedNever();
        builder.Property(receipt => receipt.ProcessedAt).HasColumnName("processed_at").IsRequired();
    }
}
