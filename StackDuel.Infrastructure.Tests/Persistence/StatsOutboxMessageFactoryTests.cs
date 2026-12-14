using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Feedback.Events;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.Games.Events;
using StackDuel.Domain.Submissions.Entities;
using StackDuel.Domain.Submissions.Enums;
using StackDuel.Domain.Submissions.Events;
using StackDuel.Domain.Submissions.ValueObjects;
using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Tests.Persistence;

public sealed class StatsOutboxMessageFactoryTests
{
    [Fact]
    public void Create_AcceptedSubmit_ReturnsSubmissionAcceptedDraft()
    {
        Submission submission = CreateSubmission(SubmissionType.Submit);
        DateTime before = DateTime.UtcNow;
        var domainEvent = new SubmissionCompletedDomainEvent(
            submission.UserId,
            submission.Id,
            SubmissionStatus.Accepted,
            null,
            SubmissionCompletionReason.Graded,
            SubmissionType.Submit
        );

        OutboxMessageDraft? draft = StatsOutboxMessageFactory.Create(domainEvent);

        Assert.NotNull(draft);
        Assert.Equal(OutboxEventTypes.SubmissionAccepted, draft.EventTypeCode);
        Assert.Equal("Submission", draft.AggregateType);
        Assert.Equal(submission.Id, draft.AggregateId);
        Assert.Equal(domainEvent, draft.Payload);
        Assert.Equal(DateTimeKind.Utc, draft.OccurredAt.Kind);
        Assert.InRange(draft.OccurredAt, before, DateTime.UtcNow);
    }

    [Theory]
    [InlineData(SubmissionType.Run, SubmissionStatus.Accepted)]
    [InlineData(SubmissionType.Submit, SubmissionStatus.WrongAnswer)]
    public void Create_NonStatsSubmission_ReturnsNull(SubmissionType type, SubmissionStatus status)
    {
        Submission submission = CreateSubmission(type);
        var domainEvent = new SubmissionCompletedDomainEvent(
            submission.UserId,
            submission.Id,
            status,
            null,
            SubmissionCompletionReason.Graded,
            type
        );

        OutboxMessageDraft? draft = StatsOutboxMessageFactory.Create(domainEvent);

        Assert.Null(draft);
    }

    [Fact]
    public void Create_CompletedGame_ReturnsGameCompletedDraft()
    {
        Guid gameId = Guid.NewGuid();
        var occurredAt = new DateTime(2026, 12, 13, 10, 30, 0, DateTimeKind.Utc);
        var domainEvent = new GameCompletedDomainEvent(gameId, GameStatus.Completed, occurredAt);

        OutboxMessageDraft? draft = StatsOutboxMessageFactory.Create(domainEvent);

        Assert.NotNull(draft);
        Assert.Equal(OutboxEventTypes.GameCompleted, draft.EventTypeCode);
        Assert.Equal("Game", draft.AggregateType);
        Assert.Equal(gameId, draft.AggregateId);
        Assert.Equal(domainEvent, draft.Payload);
        Assert.Equal(occurredAt, draft.OccurredAt);
    }

    [Fact]
    public void Create_BugFeedback_ReturnsBugReportedDraft()
    {
        Guid feedbackId = Guid.NewGuid();
        var domainEvent = new FeedbackSubmittedDomainEvent(feedbackId, Guid.NewGuid(), FeedbackType.Bug);

        OutboxMessageDraft? draft = StatsOutboxMessageFactory.Create(domainEvent);

        Assert.NotNull(draft);
        Assert.Equal(OutboxEventTypes.BugReported, draft.EventTypeCode);
        Assert.Equal("FeedbackSubmission", draft.AggregateType);
        Assert.Equal(feedbackId, draft.AggregateId);
        Assert.Equal(domainEvent, draft.Payload);
    }

    private static Submission CreateSubmission(SubmissionType type) => new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        type,
        new SourceCode("print(1)"),
        []
    );
}
