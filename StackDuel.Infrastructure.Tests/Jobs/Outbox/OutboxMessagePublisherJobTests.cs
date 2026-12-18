using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using StackDuel.Application.Messaging;
using StackDuel.Infrastructure.Jobs.Outbox;
using StackDuel.Infrastructure.Persistence;
using StackDuel.Infrastructure.Persistence.Repositories;

namespace StackDuel.Infrastructure.Tests.Jobs.Outbox;

public sealed class OutboxMessagePublisherJobTests
{
    private readonly EmptyOutboxMessageRepository _outboxMessageRepository = new();
    private readonly Mock<IMessagePublisher> _messagePublisher = new();

    private sealed class EmptyOutboxMessageRepository : IOutboxMessageRepository
    {
        public int ClaimCallCount { get; private set; }

        public Task<IReadOnlyList<ClaimedOutboxMessage>> ClaimBatchAsync(
            int batchSize,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken
        )
        {
            ClaimCallCount++;
            return Task.FromResult<IReadOnlyList<ClaimedOutboxMessage>>([]);
        }
    }

    private static StackDuelDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<StackDuelDbContext>().UseNpgsql("Host=unused").Options);

    private OutboxMessagePublisherJob CreateJob(StackDuelDbContext context) => new(
        new OutboxMessagePublisherService(
            context,
            _outboxMessageRepository,
            _messagePublisher.Object,
            NullLogger<OutboxMessagePublisherService>.Instance
        ),
        NullLogger<OutboxMessagePublisherJob>.Instance
    );

    private static IJobExecutionContext ExecutionContext(CancellationToken cancellationToken)
    {
        Mock<IJobExecutionContext> context = new();
        context.SetupGet(executionContext => executionContext.CancellationToken).Returns(cancellationToken);
        return context.Object;
    }

    [Fact]
    public async Task Execute_StopsSweepingOnceThereIsNothingLeftToClaim()
    {
        using StackDuelDbContext context = CreateContext();

        await CreateJob(context).Execute(ExecutionContext(CancellationToken.None));

        Assert.Equal(1, _outboxMessageRepository.ClaimCallCount);
    }

    [Fact]
    public async Task Execute_PassesTheSchedulersCancellationTokenThrough()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        using StackDuelDbContext context = CreateContext();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreateJob(context).Execute(ExecutionContext(cancellation.Token))
        );

        Assert.Equal(0, _outboxMessageRepository.ClaimCallCount);
    }
}