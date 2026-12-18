using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Tests.Persistence;

public sealed class AchievementEventReceiptTests
{
    [Fact]
    public void AReceiptRecordsTheOutboxMessageItAcknowledges()
    {
        Guid outboxMessageId = Guid.NewGuid();

        AchievementEventReceipt receipt = new(outboxMessageId);

        Assert.Equal(outboxMessageId, receipt.OutboxMessageId);
        Assert.NotEqual(default, receipt.ProcessedAt);
    }

    [Fact]
    public void AReceiptWithoutAnOutboxMessageIsRejected()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new AchievementEventReceipt(Guid.Empty)
        );

        Assert.Equal("outboxMessageId", exception.ParamName);
    }
}