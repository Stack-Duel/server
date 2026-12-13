namespace StackDuel.Infrastructure.Persistence;

internal static class OutboxEventTypes
{
    public const string SubmissionAccepted = "submission.accepted";
    public const string GameCompleted = "game.completed";
    public const string BugReported = "bug.reported";
}

internal sealed record OutboxMessageDraft(
    string EventTypeCode,
    string AggregateType,
    Guid AggregateId,
    object Payload,
    DateTime OccurredAt
);
