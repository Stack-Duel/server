using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Enums;

namespace StackDuel.Domain.Achievements;

public interface IAchievementDefinitionReadRepository
{
    Task<IReadOnlyList<AchievementDefinition>> FindActiveDefinitionsForStatsAsync(
        IReadOnlyCollection<AchievementStat> stats,
        CancellationToken cancellationToken = default
    );
}