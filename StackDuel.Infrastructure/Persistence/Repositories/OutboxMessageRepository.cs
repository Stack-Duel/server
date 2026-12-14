using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StackDuel.Application.Messaging.Messages;

namespace StackDuel.Infrastructure.Persistence.Repositories;

internal sealed class OutboxMessageRepository(StackDuelDbContext context) : IOutboxMessageRepository
{
    public async Task<IReadOnlyList<ClaimedOutboxMessage>> ClaimBatchAsync(
        int batchSize,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);

        string lockOwner = Guid.NewGuid().ToString("N");
        int leaseSeconds = checked((int)Math.Ceiling(leaseDuration.TotalSeconds));

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync(
            $"""
            WITH claimable_messages AS (
                SELECT id
                FROM public.outbox_messages
                WHERE published_at IS NULL
                  AND available_at <= now()
                  AND (locked_until IS NULL OR locked_until <= now())
                ORDER BY available_at, created_at, id
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
            )
            UPDATE public.outbox_messages AS message
            SET locked_by = {lockOwner},
                locked_until = now() + ({leaseSeconds} * interval '1 second'),
                attempt_count = message.attempt_count + 1
            FROM claimable_messages
            WHERE message.id = claimable_messages.id;
            """,
            cancellationToken
        );

        var rows = await (
            from message in context.OutboxMessages.AsNoTracking()
            join eventType in context.OutboxEventTypes.AsNoTracking() on message.EventTypeId equals eventType.Id
            where message.LockedBy == lockOwner
            orderby message.CreatedAt, message.Id
            select new
            {
                message.Id,
                message.EventTypeId,
                eventType.Code,
                message.SchemaVersion,
                message.AggregateType,
                message.AggregateId,
                message.Payload,
                message.OccurredAt,
                message.AttemptCount,
            }
        ).ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return rows
            .Select(row =>
            {
                using JsonDocument payloadDocument = JsonDocument.Parse(row.Payload);
                return new ClaimedOutboxMessage(
                    new OutboxEventMessage(
                        row.Id,
                        row.EventTypeId,
                        row.Code,
                        row.SchemaVersion,
                        row.AggregateType,
                        row.AggregateId,
                        payloadDocument.RootElement.Clone(),
                        row.OccurredAt
                    ),
                    row.AttemptCount,
                    lockOwner
                );
            })
            .ToArray();
    }
}
