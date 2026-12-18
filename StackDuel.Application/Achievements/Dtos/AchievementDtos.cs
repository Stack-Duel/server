using StackDuel.Domain.Achievements.Enums;

namespace StackDuel.Application.Achievements.Dtos;

public sealed record EarnedAchievementDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    AchievementCategory Category,
    AchievementTier Tier,
    string IconKey,
    bool IsSecret,
    DateTime EarnedAt
);

/// <summary>
/// <paramref name="ProgressPercent"/> is null for achievements whose criteria are not a simple
/// threshold, because there is no denominator to measure against. Earned achievements always
/// report 100 so a client can render a single progress bar for every row without branching.
/// </summary>
public sealed record AchievementProgressDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    AchievementCategory Category,
    AchievementTier Tier,
    string IconKey,
    bool IsSecret,
    bool IsEarned,
    DateTime? EarnedAt,
    int? CurrentValue,
    int? Threshold,
    int? ProgressPercent
);

public sealed record MyAchievementsDto(
    int EarnedCount,
    int TotalCount,
    int HiddenSecretCount,
    IReadOnlyList<AchievementProgressDto> Achievements
);