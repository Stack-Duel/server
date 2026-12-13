using StackDuel.Domain.SubmissionJobs;
using StackDuel.Domain.SubmissionJobs.Entities;
using StackDuel.Domain.SubmissionJobs.Enums;
using StackDuel.Domain.SubmissionJobs.Exceptions;

namespace StackDuel.Domain.Tests.SubmissionJobs;

public class SubmissionJobTests
{
    private static readonly Guid FirstStep = Guid.NewGuid();
    private static readonly Guid SecondStep = Guid.NewGuid();

    private static SubmissionJob NewJob() => new(Guid.NewGuid(), Guid.NewGuid(), FirstStep);

    [Fact]
    public void Constructor_StartsPendingOnTheFirstStep()
    {
        SubmissionJob job = NewJob();

        Assert.Equal(SubmissionJobStatus.Pending, job.Status);
        Assert.Equal(FirstStep, job.CurrentStepId);
        Assert.Empty(job.Attempts);
        Assert.Null(job.CompletedAt);
    }

    [Fact]
    public void StartAttempt_MovesTheJobToRunning()
    {
        SubmissionJob job = NewJob();

        job.StartAttempt();

        Assert.Equal(SubmissionJobStatus.Running, job.Status);
    }

    [Fact]
    public void StartAttempt_FirstAttemptForAStep_IsNumberedOne()
    {
        SubmissionJob job = NewJob();

        SubmissionJobAttempt attempt = job.StartAttempt();

        Assert.Equal(1, attempt.AttemptNumber);
        Assert.Equal(FirstStep, attempt.PipelineStepId);
        Assert.Equal(SubmissionJobAttemptStatus.Processing, attempt.Status);
    }

    [Fact]
    public void StartAttempt_RetryingTheSameStep_IncrementsTheAttemptNumber()
    {
        SubmissionJob job = NewJob();

        job.StartAttempt();
        SubmissionJobAttempt second = job.StartAttempt();

        Assert.Equal(2, second.AttemptNumber);
        Assert.Equal(2, job.Attempts.Count);
    }

    [Fact]
    public void StartAttempt_AfterAdvancing_NumbersTheNewStepFromOneAgain()
    {
        SubmissionJob job = NewJob();
        job.StartAttempt();

        job.AdvanceTo(SecondStep);
        SubmissionJobAttempt attempt = job.StartAttempt();

        Assert.Equal(1, attempt.AttemptNumber);
        Assert.Equal(SecondStep, attempt.PipelineStepId);
    }

    [Fact]
    public void StartAttempt_WithNoCurrentStep_Throws()
    {
        SubmissionJob job = NewJob();
        job.Complete();

        Assert.Throws<SubmissionJobException>(job.StartAttempt);
    }

    [Fact]
    public void AdvanceTo_ReturnsTheJobToPending()
    {
        SubmissionJob job = NewJob();
        job.StartAttempt();

        job.AdvanceTo(SecondStep);

        Assert.Equal(SubmissionJobStatus.Pending, job.Status);
        Assert.Equal(SecondStep, job.CurrentStepId);
    }

    [Fact]
    public void Complete_ClearsTheCurrentStepAndStampsCompletion()
    {
        SubmissionJob job = NewJob();

        job.Complete();

        Assert.Equal(SubmissionJobStatus.Completed, job.Status);
        Assert.Null(job.CurrentStepId);
        Assert.NotNull(job.CompletedAt);
    }

    [Fact]
    public void Fail_RecordsTheReasonAndStampsCompletion()
    {
        SubmissionJob job = NewJob();

        job.Fail("judge0 timed out");

        Assert.Equal(SubmissionJobStatus.Failed, job.Status);
        Assert.Equal("judge0 timed out", job.FailureReason);
        Assert.NotNull(job.CompletedAt);
    }

    [Fact]
    public void Fail_KeepsTheCurrentStep()
    {
        SubmissionJob job = NewJob();

        job.Fail("judge0 timed out");

        Assert.Equal(FirstStep, job.CurrentStepId);
    }

    [Fact]
    public void ResetToPending_MakesAFailedJobRunnableAgain()
    {
        SubmissionJob job = NewJob();
        job.Fail("transient");

        job.ResetToPending();

        Assert.Equal(SubmissionJobStatus.Pending, job.Status);
    }

    [Fact]
    public void AttemptCountForCurrentStep_CountsOnlyTheCurrentStep()
    {
        SubmissionJob job = NewJob();
        job.StartAttempt();
        job.StartAttempt();
        job.AdvanceTo(SecondStep);
        job.StartAttempt();

        Assert.Equal(1, job.AttemptCountForCurrentStep());
    }

    [Fact]
    public void AttemptCountForCurrentStep_CompletedJob_IsZero()
    {
        SubmissionJob job = NewJob();
        job.StartAttempt();
        job.Complete();

        Assert.Equal(0, job.AttemptCountForCurrentStep());
    }

    [Fact]
    public void LockedUntil_StartsUnset()
    {
        Assert.Null(NewJob().LockedUntil);
    }
}