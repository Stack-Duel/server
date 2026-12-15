using Microsoft.EntityFrameworkCore;
using StackDuel.Application.Users;
using StackDuel.Application.Users.Dtos;
using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Repositories.Users;

internal sealed class UserStatsReadRepository(StackDuelDbContext context) : IUserStatsReadRepository
{
    public async Task<UserStatsDto> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var stats = await context
            .UserAchievementStats.AsNoTracking()
            .Include(userStats => userStats.Languages)
            .FirstOrDefaultAsync(userStats => userStats.UserId == userId, cancellationToken);

        return stats is null
            ? UserStatsDto.Empty
            : new UserStatsDto(
                stats.AcceptedSolveCount,
                stats.DistinctDifficultiesSolved,
                stats.DistinctLanguagesUsed,
                stats.SolveStreakActiveOn(DateOnly.FromDateTime(DateTime.UtcNow)),
                stats.LongestSolveStreak,
                stats.LastSolveDateUtc,
                stats.GamesPlayed,
                stats.GamesWon,
                stats.GamesLost,
                stats.GamesDrawn,
                stats.CurrentWinStreak,
                stats.LongestWinStreak,
                stats.BugReportsSubmitted
            );
    }
}