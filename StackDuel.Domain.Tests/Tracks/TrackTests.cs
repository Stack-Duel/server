using StackDuel.Domain.Audit.Entities;
using StackDuel.Domain.DailyChallenges.Entities;
using StackDuel.Domain.Tracks.Entities;

namespace StackDuel.Domain.Tests.Tracks;

public class TrackTests
{
    [Fact]
    public void Constructor_LowercasesAndTrimsTheKey()
    {
        var track = new Track("  Front-End  ", "Front End");

        Assert.Equal("front-end", track.Key);
    }

    [Fact]
    public void Constructor_TrimsTheNameButKeepsItsCasing()
    {
        var track = new Track("frontend", "  Front End  ");

        Assert.Equal("Front End", track.Name);
    }

    [Fact]
    public void Constructor_StartsActiveAndAllowingLanguageSelection()
    {
        var track = new Track("frontend", "Front End");

        Assert.True(track.IsActive);
        Assert.True(track.AllowsLanguageSelection);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankKey_Throws(string key)
    {
        Assert.Throws<ArgumentException>(() => new Track(key, "Front End"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => new Track("frontend", name));
    }

    [Fact]
    public void Deactivate_ThenActivate_RestoresActive()
    {
        var track = new Track("frontend", "Front End");

        track.Deactivate();
        Assert.False(track.IsActive);

        track.Activate();
        Assert.True(track.IsActive);
    }

    [Fact]
    public void DisableLanguageSelection_ThenEnable_RestoresIt()
    {
        var track = new Track("frontend", "Front End");

        track.DisableLanguageSelection();
        Assert.False(track.AllowsLanguageSelection);

        track.EnableLanguageSelection();
        Assert.True(track.AllowsLanguageSelection);
    }
}

public class DailyChallengeTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);

    [Fact]
    public void Constructor_SetsDateAndProblem()
    {
        var problemId = Guid.NewGuid();

        var challenge = new DailyChallenge(Today, problemId);

        Assert.Equal(Today, challenge.ChallengeDate);
        Assert.Equal(problemId, challenge.ProblemId);
    }

    [Fact]
    public void Constructor_EmptyProblemId_Throws()
    {
        Assert.Throws<ArgumentException>(() => new DailyChallenge(Today, Guid.Empty));
    }

    [Fact]
    public void UpdateProblem_ReplacesTheProblem()
    {
        var challenge = new DailyChallenge(Today, Guid.NewGuid());
        var replacement = Guid.NewGuid();

        challenge.UpdateProblem(replacement);

        Assert.Equal(replacement, challenge.ProblemId);
    }

    [Fact]
    public void UpdateProblem_EmptyProblemId_ThrowsAndKeepsTheOriginal()
    {
        var original = Guid.NewGuid();
        var challenge = new DailyChallenge(Today, original);

        Assert.Throws<ArgumentException>(() => challenge.UpdateProblem(Guid.Empty));
        Assert.Equal(original, challenge.ProblemId);
    }

    [Fact]
    public void UpdateProblem_DoesNotChangeTheDate()
    {
        var challenge = new DailyChallenge(Today, Guid.NewGuid());

        challenge.UpdateProblem(Guid.NewGuid());

        Assert.Equal(Today, challenge.ChallengeDate);
    }
}

public class AuditLogEntryTests
{
    [Fact]
    public void Create_PopulatesEveryFieldAndStampsCreation()
    {
        var actorId = Guid.NewGuid();

        AuditLogEntry entry = AuditLogEntry.Create(actorId, "admin", "problem.publish", "Problem", "42", "{}");

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(actorId, entry.ActorUserId);
        Assert.Equal("admin", entry.ActorUsername);
        Assert.Equal("problem.publish", entry.Action);
        Assert.Equal("Problem", entry.TargetType);
        Assert.Equal("42", entry.TargetId);
        Assert.Equal("{}", entry.DetailsJson);
        Assert.NotEqual(default, entry.CreatedAt);
    }

    [Fact]
    public void Create_AnonymousActor_IsAllowed()
    {
        AuditLogEntry entry = AuditLogEntry.Create(null, "unknown", "user.signin", null, null, null);

        Assert.Null(entry.ActorUserId);
        Assert.Null(entry.TargetType);
        Assert.Null(entry.TargetId);
        Assert.Null(entry.DetailsJson);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankActorUsername_Throws(string actorUsername)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLogEntry.Create(Guid.NewGuid(), actorUsername, "problem.publish", null, null, null)
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankAction_Throws(string action)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLogEntry.Create(Guid.NewGuid(), "admin", action, null, null, null)
        );
    }

    [Fact]
    public void Create_TwoEntries_GetDistinctIds()
    {
        AuditLogEntry first = AuditLogEntry.Create(null, "admin", "a", null, null, null);
        AuditLogEntry second = AuditLogEntry.Create(null, "admin", "a", null, null, null);

        Assert.NotEqual(first.Id, second.Id);
    }
}