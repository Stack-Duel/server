using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StackDuel.Infrastructure.Persistence.Configuration;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).HasColumnName("id");
        builder.Property(message => message.EventTypeId).HasColumnName("event_type_id").IsRequired();
        builder.Property(message => message.SchemaVersion).HasColumnName("schema_version").IsRequired();
        builder.Property(message => message.AggregateType).HasColumnName("aggregate_type").HasMaxLength(100).IsRequired();
        builder.Property(message => message.AggregateId).HasColumnName("aggregate_id").IsRequired();
        builder.Property(message => message.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(message => message.OccurredAt).HasColumnName("occurred_at").IsRequired();
        builder.Property(message => message.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(message => message.AvailableAt).HasColumnName("available_at").IsRequired();
        builder.Property(message => message.AttemptCount).HasColumnName("attempt_count").IsRequired();
        builder.Property(message => message.LockedBy).HasColumnName("locked_by").HasMaxLength(200);
        builder.Property(message => message.LockedUntil).HasColumnName("locked_until");
        builder.Property(message => message.PublishedAt).HasColumnName("published_at");
        builder.Property(message => message.LastError).HasColumnName("last_error");

        builder
            .HasOne<OutboxEventType>()
            .WithMany()
            .HasForeignKey(message => message.EventTypeId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(message => new { message.EventTypeId, message.AggregateType, message.AggregateId }).IsUnique();
    }
}
