using StackDuel.Domain.SubmissionJobs;
using StackDuel.Domain.SubmissionJobs.Entities;
using StackDuel.Domain.SubmissionJobs.Enums;

namespace StackDuel.Domain.Tests.SubmissionJobs;

public class SubmissionJobAttemptTests
{
    private static SubmissionJobAttempt NewAttempt() =>
        new SubmissionJob(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()).StartAttempt();

    [Fact]
    public void Constructor_StartsProcessingWithNoOutcome()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        Assert.Equal(SubmissionJobAttemptStatus.Processing, attempt.Status);
        Assert.Null(attempt.CompletedAt);
        Assert.Null(attempt.DurationMs);
        Assert.Null(attempt.Error);
    }

    [Fact]
    public void Succeed_RecordsBothPayloads()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Succeed("request", "response");

        Assert.Equal(SubmissionJobAttemptStatus.Succeeded, attempt.Status);
        Assert.Equal("request", attempt.RequestPayload);
        Assert.Equal("response", attempt.ResponsePayload);
        Assert.Null(attempt.Error);
    }

    [Fact]
    public void Succeed_StampsCompletionAndDuration()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Succeed(null, null);

        Assert.NotNull(attempt.CompletedAt);
        Assert.NotNull(attempt.DurationMs);
        Assert.True(attempt.DurationMs >= 0);
    }

    [Fact]
    public void Fail_RecordsTheError()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Fail("connection reset");

        Assert.Equal(SubmissionJobAttemptStatus.Failed, attempt.Status);
        Assert.Equal("connection reset", attempt.Error);
        Assert.NotNull(attempt.CompletedAt);
    }

    [Fact]
    public void Fail_PayloadsAreOptional()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Fail("connection reset");

        Assert.Null(attempt.RequestPayload);
        Assert.Null(attempt.ResponsePayload);
    }

    [Fact]
    public void Fail_CanCarryThePayloadsThatProducedIt()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Fail("bad request", "request", "response");

        Assert.Equal("request", attempt.RequestPayload);
        Assert.Equal("response", attempt.ResponsePayload);
    }

    [Fact]
    public void Abandon_CompletesWithoutAnError()
    {
        SubmissionJobAttempt attempt = NewAttempt();

        attempt.Abandon();

        Assert.Equal(SubmissionJobAttemptStatus.Abandoned, attempt.Status);
        Assert.Null(attempt.Error);
        Assert.NotNull(attempt.CompletedAt);
        Assert.NotNull(attempt.DurationMs);
    }
}