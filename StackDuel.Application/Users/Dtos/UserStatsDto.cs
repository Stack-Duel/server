namespace StackDuel.Application.Users.Dtos;

public sealed record UserStatsDto(
    int AcceptedSolveCount,
    int DistinctDifficultiesSolved,
    int DistinctLanguagesUsed,
    int CurrentSolveStreak,
    int LongestSolveStreak,
    DateOnly? LastSolveDateUtc,
    int GamesPlayed,
    int GamesWon,
    int GamesLost,
    int GamesDrawn,
    int CurrentWinStreak,
    int LongestWinStreak,
    int BugReportsSubmitted
)
{
    public static UserStatsDto Empty { get; } = new(0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, 0, 0);
}
