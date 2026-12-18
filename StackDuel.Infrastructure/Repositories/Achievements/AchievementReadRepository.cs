using Microsoft.EntityFrameworkCore;
using StackDuel.Application.Achievements;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Repositories.Achievements;

internal sealed class AchievementReadRepository(StackDuelDbContext context) : IAchievementReadRepository
{
    public async Task<IReadOnlyList<AchievementDefinition>> GetActiveDefinitionsAsync(
        CancellationToken cancellationToken = default
    ) =>
        await context
            .AchievementDefinitions.AsNoTracking()
            .Where(definition => definition.IsActive)
            .OrderBy(definition => definition.Category)
            .ThenBy(definition => definition.Tier)
            .ThenBy(definition => definition.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, DateTime>> GetEarnedAtByDefinitionIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    ) =>
        await context
            .UserAchievements.AsNoTracking()
            .Where(achievement => achievement.UserId == userId)
            .ToDictionaryAsync(
                achievement => achievement.AchievementDefinitionId,
                achievement => achievement.EarnedAt,
                cancellationToken
            );
    public async Task<AchievementDefinition?> FindDefinitionAsync(
        Guid definitionId,
        CancellationToken cancellationToken = default
    ) =>
        await context
            .AchievementDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(definition => definition.Id == definitionId, cancellationToken);

}