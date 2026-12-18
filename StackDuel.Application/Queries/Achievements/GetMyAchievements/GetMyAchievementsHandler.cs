using Ardalis.Result;
using StackDuel.Application.Achievements;
using StackDuel.Application.Achievements.Dtos;
using StackDuel.Application.Users;
using StackDuel.Application.Users.Dtos;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Enums;

namespace StackDuel.Application.Queries.Achievements.GetMyAchievements;

internal sealed class GetMyAchievementsHandler(
    IAchievementReadRepository achievementReadRepository,
    IUserStatsReadRepository userStatsReadRepository
) : IQueryHandler<GetMyAchievementsQuery, MyAchievementsDto>
{
    public async Task<Result<MyAchievementsDto>> Handle(
        GetMyAchievementsQuery request,
        CancellationToken cancellationToken
    )
    {
        var definitions = await achievementReadRepository.GetActiveDefinitionsAsync(cancellationToken);
        var earnedAtByDefinitionId = await achievementReadRepository.GetEarnedAtByDefinitionIdAsync(
            request.UserId,
            cancellationToken
        );
        UserStatsDto stats = await userStatsReadRepository.FindByUserIdAsync(request.UserId, cancellationToken);

        List<AchievementProgressDto> achievements = [];
        int hiddenSecretCount = 0;

        foreach (AchievementDefinition definition in definitions)
        {
            bool isEarned = earnedAtByDefinitionId.TryGetValue(definition.Id, out DateTime earnedAt);

            if (!isEarned && definition.IsSecret)
            {
                hiddenSecretCount++;
                continue;
            }

            achievements.Add(ToDto(definition, isEarned, isEarned ? earnedAt : null, stats));
        }

        return Result.Success(
            new MyAchievementsDto(
                earnedAtByDefinitionId.Count,
                definitions.Count,
                hiddenSecretCount,
                achievements
            )
        );
    }

    private static AchievementProgressDto ToDto(
        AchievementDefinition definition,
        bool isEarned,
        DateTime? earnedAt,
        UserStatsDto stats
    )
    {
        int? threshold = definition.CriteriaType == AchievementCriteriaType.Threshold
            ? definition.CriteriaThreshold
            : null;
        int? currentValue = definition.CriteriaStat.HasValue
            ? StatValue(stats, definition.CriteriaStat.Value)
            : null;

        return new AchievementProgressDto(
            definition.Id,
            definition.Code.Value,
            definition.Name,
            definition.Description,
            definition.Category,
            definition.Tier,
            definition.IconKey,
            definition.IsSecret,
            isEarned,
            earnedAt,
            currentValue,
            threshold,
            ProgressPercent(isEarned, currentValue, threshold)
        );
    }

    // An earned achievement reports 100 even when its stat has since decayed (a current streak
    // can fall), because the award itself is permanent and a bar that slid backwards after
    // unlocking would read as a bug.
    private static int? ProgressPercent(bool isEarned, int? currentValue, int? threshold)
    {
        if (isEarned)
            return 100;

        if (currentValue is null || threshold is not > 0)
            return null;

        return Math.Clamp((int)(currentValue.Value * 100L / threshold.Value), 0, 100);
    }

    private static int StatValue(UserStatsDto stats, AchievementStat stat) =>
        stat switch
        {
            AchievementStat.AcceptedSolveCount => stats.AcceptedSolveCount,
            AchievementStat.DistinctDifficultiesSolved => stats.DistinctDifficultiesSolved,
            AchievementStat.DistinctLanguagesUsed => stats.DistinctLanguagesUsed,
            AchievementStat.LongestSolveStreak => stats.LongestSolveStreak,
            AchievementStat.GamesPlayed => stats.GamesPlayed,
            AchievementStat.GamesWon => stats.GamesWon,
            AchievementStat.LongestWinStreak => stats.LongestWinStreak,
            AchievementStat.BugReportsSubmitted => stats.BugReportsSubmitted,
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, null),
        };
}