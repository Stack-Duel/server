namespace StackDuel.Infrastructure.Persistence;

internal sealed class AchievementEventReceipt
{
    public AchievementEventReceipt(Guid outboxMessageId)
    {
        if (outboxMessageId == Guid.Empty)
            throw new ArgumentException("Outbox message id must not be empty.", nameof(outboxMessageId));

        OutboxMessageId = outboxMessageId;
        ProcessedAt = DateTime.UtcNow;
    }

    private AchievementEventReceipt() { }

    public Guid OutboxMessageId { get; private set; }

    public DateTime ProcessedAt { get; private set; }
}
