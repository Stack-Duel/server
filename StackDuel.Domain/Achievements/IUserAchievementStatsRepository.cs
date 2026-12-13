using StackDuel.Domain.Achievements.Entities;

namespace StackDuel.Domain.Achievements;

public interface IUserAchievementStatsRepository
{
    Task<UserAchievementStats> GetOrCreateForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task SaveAsync(UserAchievementStats stats, CancellationToken cancellationToken = default);
}