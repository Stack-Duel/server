using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackDuel.Application.Events;
using StackDuel.Application.Messaging;
using StackDuel.Application.Messaging.Messages;
using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Feedback.Events;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.Games.Events;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Submissions.Enums;
using StackDuel.Domain.Submissions.Events;

namespace StackDuel.Application.Tests.Events;

public sealed class MediatRDomainEventDispatcherTests
{
    private readonly Mock<IPublisher> _domainEventPublisher = new();
    private readonly Mock<IMessagePublisher> _messagePublisher = new();

    public MediatRDomainEventDispatcherTests() => _domainEventPublisher
        .Setup(publisher => publisher.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()))
        .Returns(Task.CompletedTask);

    [Fact]
    public async Task DispatchAsync_WhenAchievementStatEventsOccur_PublishesSingleOutboxWakeup()
    {
        IDomainEvent[] events =
        [
            new SubmissionCompletedDomainEvent(
                Guid.NewGuid(),
                Guid.NewGuid(),
                SubmissionStatus.Accepted,
                null,
                SubmissionCompletionReason.Graded,
                SubmissionType.Submit
            ),
            new GameCompletedDomainEvent(Guid.NewGuid(), GameStatus.Completed, DateTime.UtcNow),
            new FeedbackSubmittedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), FeedbackType.Bug),
        ];

        await CreateDispatcher().DispatchAsync(events);

        _messagePublisher.Verify(
            publisher => publisher.PublishAsync(It.IsAny<OutboxMessagesAvailableMessage>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        _domainEventPublisher.Verify(
            publisher => publisher.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()),
            Times.Exactly(events.Length)
        );
    }

    [Fact]
    public async Task DispatchAsync_WhenNoAchievementStatEventOccurs_DoesNotPublishOutboxWakeup()
    {
        IDomainEvent[] events =
        [
            new SubmissionCompletedDomainEvent(
                Guid.NewGuid(),
                Guid.NewGuid(),
                SubmissionStatus.WrongAnswer,
                null,
                SubmissionCompletionReason.Graded,
                SubmissionType.Submit
            ),
            new FeedbackSubmittedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), FeedbackType.General),
        ];

        await CreateDispatcher().DispatchAsync(events);

        _messagePublisher.Verify(
            publisher => publisher.PublishAsync(It.IsAny<OutboxMessagesAvailableMessage>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task DispatchAsync_WhenTheWakeupPublishFails_StillDispatchesEveryDomainEvent()
    {
        _messagePublisher
            .Setup(publisher =>
                publisher.PublishAsync(It.IsAny<OutboxMessagesAvailableMessage>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("broker is unreachable"));
        IDomainEvent[] events =
        [
            new FeedbackSubmittedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), FeedbackType.Bug),
        ];

        Exception? thrown = await Record.ExceptionAsync(() => CreateDispatcher().DispatchAsync(events));

        Assert.Null(thrown);
        _domainEventPublisher.Verify(
            publisher => publisher.Publish(It.IsAny<INotification>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DispatchAsync_WhenCancelledDuringTheWakeupPublish_PropagatesTheCancellation()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        _messagePublisher
            .Setup(publisher =>
                publisher.PublishAsync(It.IsAny<OutboxMessagesAvailableMessage>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new OperationCanceledException(cancellation.Token));
        IDomainEvent[] events =
        [
            new FeedbackSubmittedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), FeedbackType.Bug),
        ];

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreateDispatcher().DispatchAsync(events, cancellation.Token)
        );
    }

    [Fact]
    public async Task DispatchAsync_WhenAGameEndsWithoutCompleting_DoesNotPublishOutboxWakeup()
    {
        IDomainEvent[] events =
        [
            new GameCompletedDomainEvent(Guid.NewGuid(), GameStatus.Cancelled, DateTime.UtcNow),
        ];

        await CreateDispatcher().DispatchAsync(events);

        _messagePublisher.Verify(
            publisher =>
                publisher.PublishAsync(It.IsAny<OutboxMessagesAvailableMessage>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    private MediatRDomainEventDispatcher CreateDispatcher() => new(
        _domainEventPublisher.Object,
        _messagePublisher.Object,
        NullLogger<MediatRDomainEventDispatcher>.Instance
    );
}