using StackDuel.Domain.Achievements.Entities;

namespace StackDuel.Application.Achievements;

public interface IAchievementReadRepository
{
    Task<IReadOnlyList<AchievementDefinition>> GetActiveDefinitionsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, DateTime>> GetEarnedAtByDefinitionIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<AchievementDefinition?> FindDefinitionAsync(
        Guid definitionId,
        CancellationToken cancellationToken = default
    );
}