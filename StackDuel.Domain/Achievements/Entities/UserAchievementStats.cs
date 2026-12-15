using StackDuel.Domain.Achievements.Enums;
using StackDuel.Domain.Problems.Enums;
using StackDuel.Domain.SeedWork;
using System.Numerics;

namespace StackDuel.Domain.Achievements.Entities;

public sealed class UserAchievementStats : Entity
{
    public UserAchievementStats(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User id must not be empty.", nameof(userId));

        UserId = userId;
    }

    private UserAchievementStats() { }

    public void ReplaceCalculatedValuesFrom(UserAchievementStats calculated)
    {
        ArgumentNullException.ThrowIfNull(calculated);
        if (UserId != calculated.UserId)
            throw new ArgumentException("Calculated stats must belong to the same user.", nameof(calculated));

        AcceptedSolveCount = calculated.AcceptedSolveCount;
        _solvedDifficultyMask = calculated._solvedDifficultyMask;
        CurrentSolveStreak = calculated.CurrentSolveStreak;
        LongestSolveStreak = calculated.LongestSolveStreak;
        LastSolveDateUtc = calculated.LastSolveDateUtc;
        GamesPlayed = calculated.GamesPlayed;
        GamesWon = calculated.GamesWon;
        GamesLost = calculated.GamesLost;
        GamesDrawn = calculated.GamesDrawn;
        CurrentWinStreak = calculated.CurrentWinStreak;
        LongestWinStreak = calculated.LongestWinStreak;
        BugReportsSubmitted = calculated.BugReportsSubmitted;

        ReplaceLanguagesWith(calculated._languages);
    }

    private void ReplaceLanguagesWith(IReadOnlyCollection<UserAchievementStatLanguage> calculatedLanguages)
    {
        HashSet<Guid> calculatedLanguageIds = [.. calculatedLanguages.Select(language => language.LanguageId)];

        _languages.RemoveAll(language => !calculatedLanguageIds.Contains(language.LanguageId));

        foreach (Guid languageId in calculatedLanguageIds)
            RecordLanguageUsed(languageId);
    }

    public void RecordAcceptedSolve(DifficultyTier difficulty, DateOnly solvedOnUtc)
    {
        AcceptedSolveCount++;

        _solvedDifficultyMask |= 1 << ((int)difficulty - 1);

        UpdateSolveStreak(solvedOnUtc);
    }

    public void RecordLanguageUsed(Guid languageId)
    {
        if (_languages.Any(l => l.LanguageId == languageId))
            return;

        _languages.Add(new UserAchievementStatLanguage(languageId));
    }

    public void RecordGameResult(GameOutcome outcome)
    {
        GamesPlayed++;

        switch (outcome)
        {
            case GameOutcome.Won:
                GamesWon++;
                CurrentWinStreak++;
                LongestWinStreak = Math.Max(LongestWinStreak, CurrentWinStreak);
                break;
            case GameOutcome.Lost:
                GamesLost++;
                CurrentWinStreak = 0;
                break;
            case GameOutcome.Drawn:
                GamesDrawn++;
                break;
            case GameOutcome.Solo:
                break;
        }
    }

    public void RecordBugReport() => BugReportsSubmitted++;

    public int GetStatValue(AchievementStat stat) =>
        stat switch
        {
            AchievementStat.AcceptedSolveCount => AcceptedSolveCount,
            AchievementStat.DistinctDifficultiesSolved => DistinctDifficultiesSolved,
            AchievementStat.DistinctLanguagesUsed => DistinctLanguagesUsed,
            AchievementStat.LongestSolveStreak => LongestSolveStreak,
            AchievementStat.GamesPlayed => GamesPlayed,
            AchievementStat.GamesWon => GamesWon,
            AchievementStat.LongestWinStreak => LongestWinStreak,
            AchievementStat.BugReportsSubmitted => BugReportsSubmitted,
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, null),
        };

    public int SolveStreakActiveOn(DateOnly todayUtc) =>
        LastSolveDateUtc.HasValue && LastSolveDateUtc.Value >= todayUtc.AddDays(-1) ? CurrentSolveStreak : 0;

    public void ExpireSolveStreakNotActiveOn(DateOnly todayUtc) => CurrentSolveStreak = SolveStreakActiveOn(todayUtc);

    private void UpdateSolveStreak(DateOnly solvedOnUtc)
    {
        if (LastSolveDateUtc.HasValue)
        {
            DateOnly lastSolve = LastSolveDateUtc.Value;
            if (solvedOnUtc <= lastSolve)
                return;

            CurrentSolveStreak = solvedOnUtc == lastSolve.AddDays(1) ? CurrentSolveStreak + 1 : 1;
        }
        else
        {
            CurrentSolveStreak = 1;
        }

        LastSolveDateUtc = solvedOnUtc;
        LongestSolveStreak = Math.Max(LongestSolveStreak, CurrentSolveStreak);
    }

    public Guid UserId { get; private set; }

    public int AcceptedSolveCount { get; private set; }

    public int DistinctDifficultiesSolved => BitOperations.PopCount((uint)_solvedDifficultyMask);

    public int DistinctLanguagesUsed => _languages.Count;

    public int CurrentSolveStreak { get; private set; }

    public int LongestSolveStreak { get; private set; }

    public DateOnly? LastSolveDateUtc { get; private set; }

    public int GamesPlayed { get; private set; }

    public int GamesWon { get; private set; }

    public int GamesLost { get; private set; }

    public int GamesDrawn { get; private set; }

    public int CurrentWinStreak { get; private set; }

    public int LongestWinStreak { get; private set; }

    public int BugReportsSubmitted { get; private set; }

    public IReadOnlyCollection<UserAchievementStatLanguage> Languages => _languages.AsReadOnly();

    private int _solvedDifficultyMask;

    private readonly List<UserAchievementStatLanguage> _languages = [];
}

public sealed class UserAchievementStatLanguage : Entity
{
    public UserAchievementStatLanguage(Guid languageId)
    {
        if (languageId == Guid.Empty)
            throw new ArgumentException("Language id must not be empty.", nameof(languageId));

        LanguageId = languageId;
    }

    private UserAchievementStatLanguage() { }

    public Guid LanguageId { get; private set; }
}