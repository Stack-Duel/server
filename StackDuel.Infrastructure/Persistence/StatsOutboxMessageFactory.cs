using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Feedback.Events;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.Games.Events;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Submissions.Entities;
using StackDuel.Domain.Submissions.Enums;
using StackDuel.Domain.Submissions.Events;

namespace StackDuel.Infrastructure.Persistence;

internal static class StatsOutboxMessageFactory
{
    public static OutboxMessageDraft? Create(IDomainEvent domainEvent, Submission? submission) => domainEvent switch
    {
        SubmissionCompletedDomainEvent { Status: SubmissionStatus.Accepted } accepted
            when submission?.Type == SubmissionType.Submit => new OutboxMessageDraft(
                OutboxEventTypes.SubmissionAccepted,
                "Submission",
                accepted.SubmissionId,
                accepted,
                DateTime.UtcNow
            ),
        GameCompletedDomainEvent { Status: GameStatus.Completed } completed => new OutboxMessageDraft(
            OutboxEventTypes.GameCompleted,
            "Game",
            completed.GameId,
            completed,
            completed.EndedAt
        ),
        FeedbackSubmittedDomainEvent { Type: FeedbackType.Bug } bug => new OutboxMessageDraft(
            OutboxEventTypes.BugReported,
            "FeedbackSubmission",
            bug.FeedbackSubmissionId,
            bug,
            DateTime.UtcNow
        ),
        _ => null,
    };
}
