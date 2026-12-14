using MediatR;
using Microsoft.Extensions.Logging;
using StackDuel.Application.Messaging;
using StackDuel.Application.Messaging.Messages;
using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Feedback.Events;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.Games.Events;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Submissions.Enums;
using StackDuel.Domain.Submissions.Events;

namespace StackDuel.Application.Events;

internal sealed partial class MediatRDomainEventDispatcher(
    IPublisher publisher,
    IMessagePublisher messagePublisher,
    ILogger<MediatRDomainEventDispatcher> logger
) : IDomainEventDispatcher
{
    public async Task DispatchAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default
    )
    {
        IDomainEvent[] events = [.. domainEvents];

        foreach (IDomainEvent domainEvent in events)
        {
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
            var notification = (INotification)Activator.CreateInstance(notificationType, domainEvent)!;
            await publisher.Publish(notification, cancellationToken);
        }

        if (events.Any(RequiresOutboxWakeup))
            await PublishOutboxWakeupAsync(cancellationToken);
    }

    private static bool RequiresOutboxWakeup(IDomainEvent domainEvent) => domainEvent switch
    {
        SubmissionCompletedDomainEvent { Status: SubmissionStatus.Accepted, Type: SubmissionType.Submit } => true,
        GameCompletedDomainEvent { Status: GameStatus.Completed } => true,
        FeedbackSubmittedDomainEvent { Type: FeedbackType.Bug } => true,
        _ => false,
    };

    private async Task PublishOutboxWakeupAsync(CancellationToken cancellationToken)
    {
        try
        {
            await messagePublisher.PublishAsync(new OutboxMessagesAvailableMessage(), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogWakeupPublishFailure(exception);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to publish the outbox wake-up message; the scheduled sweep will retry"
    )]
    private partial void LogWakeupPublishFailure(Exception exception);
}
