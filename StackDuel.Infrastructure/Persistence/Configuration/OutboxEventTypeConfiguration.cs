using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StackDuel.Infrastructure.Persistence.Configuration;

internal sealed class OutboxEventTypeConfiguration : IEntityTypeConfiguration<OutboxEventType>
{
    public void Configure(EntityTypeBuilder<OutboxEventType> builder)
    {
        builder.ToTable("event_types");
        builder.HasKey(eventType => eventType.Id);
        builder.Property(eventType => eventType.Id).HasColumnName("id");
        builder.Property(eventType => eventType.Code).HasColumnName("code").HasMaxLength(100).IsRequired();
        builder.HasIndex(eventType => eventType.Code).IsUnique();
        builder
            .Property(eventType => eventType.Description)
            .HasColumnName("description")
            .HasMaxLength(500)
            .IsRequired();
    }
}
