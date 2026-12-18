using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StackDuel.Application.Messaging;
using StackDuel.Infrastructure.Persistence;
using StackDuel.Infrastructure.Persistence.Repositories;

namespace StackDuel.Infrastructure.Jobs.Outbox;

internal sealed partial class OutboxMessagePublisherService(
    StackDuelDbContext context,
    IOutboxMessageRepository outboxMessageRepository,
    IMessagePublisher messagePublisher,
    ILogger<OutboxMessagePublisherService> logger
)
{
    private const int BatchSize = 100;
    private static readonly TimeSpan ClaimLease = TimeSpan.FromMinutes(5);

    public async Task PublishAvailableAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            IReadOnlyList<ClaimedOutboxMessage> batch = await ClaimBatchAsync(cancellationToken);
            if (batch.Count == 0)
                return;

            try
            {
                await messagePublisher.PublishBatchAsync(
                    batch.Select(item => item.Message).ToArray(),
                    cancellationToken
                );
                await MarkPublishedAsync(batch, cancellationToken);

                LogPublishedBatch(batch.Count);
            }
            catch (Exception exception)
            {
                try
                {
                    await ReleaseBatchForRetryAsync(batch, exception, CancellationToken.None);
                }
                catch (Exception releaseException)
                {
                    LogReleaseFailure(releaseException, batch.Count);
                }

                LogPublishFailure(exception, batch.Count);
                throw;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task<IReadOnlyList<ClaimedOutboxMessage>> ClaimBatchAsync(CancellationToken cancellationToken) =>
        await outboxMessageRepository.ClaimBatchAsync(BatchSize, ClaimLease, cancellationToken);

    private async Task MarkPublishedAsync(IReadOnlyCollection<ClaimedOutboxMessage> batch, CancellationToken cancellationToken)
    {
        Guid[] messageIds = [.. batch.Select(item => item.Message.OutboxMessageId)];
        DateTime publishedAt = DateTime.UtcNow;
        string lockOwner = batch.First().LockOwner;

        int updated = await context.OutboxMessages
            .Where(message => messageIds.Contains(message.Id) && message.LockedBy == lockOwner)
            .ExecuteUpdateAsync(
                setters =>
                    setters.SetProperty(message => message.PublishedAt, publishedAt)
                        .SetProperty(message => message.LockedBy, (string?)null)
                        .SetProperty(message => message.LockedUntil, (DateTime?)null)
                        .SetProperty(message => message.LastError, (string?)null),
                cancellationToken
            );

        if (updated != batch.Count)
            LogExpiredClaimOnPublishedBatch(batch.Count - updated, batch.Count);
    }

    private async Task ReleaseBatchForRetryAsync(
        IReadOnlyCollection<ClaimedOutboxMessage> batch,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        Guid[] messageIds = [.. batch.Select(item => item.Message.OutboxMessageId)];
        string lockOwner = batch.First().LockOwner;
        int highestAttemptCount = batch.Max(item => item.AttemptCount);
        int retryDelaySeconds = Math.Min(300, 1 << Math.Min(highestAttemptCount, 8));
        DateTime availableAt = DateTime.UtcNow.AddSeconds(retryDelaySeconds);
        string lastError = exception.Message.Length <= 4000 ? exception.Message : exception.Message[..4000];

        await context.OutboxMessages
            .Where(message => messageIds.Contains(message.Id) && message.LockedBy == lockOwner)
            .ExecuteUpdateAsync(
                setters =>
                    setters.SetProperty(message => message.LockedBy, (string?)null)
                        .SetProperty(message => message.LockedUntil, (DateTime?)null)
                        .SetProperty(message => message.AvailableAt, availableAt)
                        .SetProperty(message => message.LastError, lastError),
                cancellationToken
            );
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Published {OutboxMessageCount} outbox messages but the claim lease had expired for {ExpiredCount} of them; they will be published again"
    )]
    private partial void LogExpiredClaimOnPublishedBatch(int expiredCount, int outboxMessageCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {OutboxMessageCount} outbox messages")]
    private partial void LogPublishedBatch(int outboxMessageCount);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Failed to release {OutboxMessageCount} outbox messages after a publishing failure"
    )]
    private partial void LogReleaseFailure(Exception exception, int outboxMessageCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed publishing a batch of {OutboxMessageCount} outbox messages")]
    private partial void LogPublishFailure(Exception exception, int outboxMessageCount);
}