using Ardalis.Result;
using Moq;
using StackDuel.Application.Achievements;
using StackDuel.Application.Achievements.Dtos;
using StackDuel.Application.Queries.Achievements.GetMyAchievements;
using StackDuel.Application.Users;
using StackDuel.Application.Users.Dtos;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Enums;
using StackDuel.Domain.Achievements.ValueObjects;

namespace StackDuel.Application.Tests.Queries.Achievements.GetMyAchievements;

public class GetMyAchievementsHandlerTests
{
    private readonly Mock<IAchievementReadRepository> _achievementReadRepository = new();
    private readonly Mock<IUserStatsReadRepository> _userStatsReadRepository = new();
    private readonly GetMyAchievementsHandler _handler;

    private readonly Guid _userId = Guid.NewGuid();

    public GetMyAchievementsHandlerTests()
    {
        _handler = new GetMyAchievementsHandler(_achievementReadRepository.Object, _userStatsReadRepository.Object);

        _userStatsReadRepository
            .Setup(x => x.FindByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserStatsDto.Empty);
        _achievementReadRepository
            .Setup(x => x.GetEarnedAtByDefinitionIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyDictionary<Guid, DateTime>)new Dictionary<Guid, DateTime>());
    }

    private static AchievementDefinition Threshold(
        string code,
        AchievementStat stat,
        int threshold,
        bool isSecret = false
    ) =>
        AchievementDefinition.CreateThreshold(
            new AchievementCode(code),
            code,
            "description",
            AchievementCategory.Solving,
            AchievementTier.Bronze,
            "icon",
            isSecret,
            stat,
            threshold
        );

    private static AchievementDefinition Custom(string code) =>
        AchievementDefinition.CreateCustom(
            new AchievementCode(code),
            code,
            "description",
            AchievementCategory.Solving,
            AchievementTier.Gold,
            "icon",
            isSecret: false,
            customRuleKey: "rule"
        );

    private void StubCatalog(
        IReadOnlyList<AchievementDefinition> definitions,
        Dictionary<Guid, DateTime>? earned = null,
        UserStatsDto? stats = null
    )
    {
        _achievementReadRepository
            .Setup(x => x.GetActiveDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(definitions);
        _achievementReadRepository
            .Setup(x => x.GetEarnedAtByDefinitionIdAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyDictionary<Guid, DateTime>)(earned ?? new Dictionary<Guid, DateTime>()));

        if (stats is not null)
        {
            _userStatsReadRepository
                .Setup(x => x.FindByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(stats);
        }
    }

    private Task<Result<MyAchievementsDto>> HandleAsync() =>
        _handler.Handle(new GetMyAchievementsQuery(_userId), CancellationToken.None);

    private static UserStatsDto StatsWithSolves(int acceptedSolveCount) =>
        UserStatsDto.Empty with
        {
            AcceptedSolveCount = acceptedSolveCount,
        };

    [Fact]
    public async Task Handle_UnearnedThreshold_ReportsProgressTowardsIt()
    {
        StubCatalog([Threshold("ten-solves", AchievementStat.AcceptedSolveCount, 10)], stats: StatsWithSolves(7));

        AchievementProgressDto achievement = Assert.Single((await HandleAsync()).Value.Achievements);

        Assert.False(achievement.IsEarned);
        Assert.Equal(7, achievement.CurrentValue);
        Assert.Equal(10, achievement.Threshold);
        Assert.Equal(70, achievement.ProgressPercent);
    }

    [Fact]
    public async Task Handle_ProgressIsFlooredSoAThresholdIsNeverReportedCompleteEarly()
    {
        StubCatalog([Threshold("three-solves", AchievementStat.AcceptedSolveCount, 3)], stats: StatsWithSolves(2));

        AchievementProgressDto achievement = Assert.Single((await HandleAsync()).Value.Achievements);

        Assert.Equal(66, achievement.ProgressPercent);
    }

    [Fact]
    public async Task Handle_EarnedAchievement_Reports100EvenWhenTheStatHasSinceDecayed()
    {
        AchievementDefinition definition = Threshold("streak-7", AchievementStat.LongestSolveStreak, 7);
        DateTime earnedAt = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        StubCatalog(
            [definition],
            new Dictionary<Guid, DateTime> { [definition.Id] = earnedAt },
            UserStatsDto.Empty with
            {
                LongestSolveStreak = 0,
            }
        );

        AchievementProgressDto achievement = Assert.Single((await HandleAsync()).Value.Achievements);

        Assert.True(achievement.IsEarned);
        Assert.Equal(earnedAt, achievement.EarnedAt);
        Assert.Equal(100, achievement.ProgressPercent);
    }

    [Fact]
    public async Task Handle_ProgressBeyondTheThreshold_IsClampedTo100()
    {
        StubCatalog([Threshold("ten-solves", AchievementStat.AcceptedSolveCount, 10)], stats: StatsWithSolves(50));

        AchievementProgressDto achievement = Assert.Single((await HandleAsync()).Value.Achievements);

        Assert.Equal(100, achievement.ProgressPercent);
    }

    [Fact]
    public async Task Handle_CustomCriteria_HasNoProgressToReport()
    {
        StubCatalog([Custom("mystery")]);

        AchievementProgressDto achievement = Assert.Single((await HandleAsync()).Value.Achievements);

        Assert.Null(achievement.ProgressPercent);
        Assert.Null(achievement.Threshold);
        Assert.Null(achievement.CurrentValue);
    }

    [Fact]
    public async Task Handle_UnearnedSecretAchievement_IsHiddenButCounted()
    {
        StubCatalog(
            [
                Threshold("ten-solves", AchievementStat.AcceptedSolveCount, 10),
                Threshold("hidden-one", AchievementStat.GamesWon, 5, isSecret: true),
            ]
        );

        MyAchievementsDto result = (await HandleAsync()).Value;

        Assert.Equal(["ten-solves"], result.Achievements.Select(achievement => achievement.Code));
        Assert.Equal(1, result.HiddenSecretCount);
        Assert.Equal(2, result.TotalCount);
    }

    [Fact]
    public async Task Handle_EarnedSecretAchievement_IsRevealed()
    {
        AchievementDefinition secret = Threshold("hidden-one", AchievementStat.GamesWon, 5, isSecret: true);
        StubCatalog([secret], new Dictionary<Guid, DateTime> { [secret.Id] = DateTime.UtcNow });

        MyAchievementsDto result = (await HandleAsync()).Value;

        AchievementProgressDto achievement = Assert.Single(result.Achievements);
        Assert.True(achievement.IsSecret);
        Assert.True(achievement.IsEarned);
        Assert.Equal(0, result.HiddenSecretCount);
    }

    [Fact]
    public async Task Handle_CountsEarnedAgainstTheWholeActiveCatalog()
    {
        AchievementDefinition earned = Threshold("ten-solves", AchievementStat.AcceptedSolveCount, 10);
        StubCatalog(
            [earned, Threshold("polyglot", AchievementStat.DistinctLanguagesUsed, 3), Custom("mystery")],
            new Dictionary<Guid, DateTime> { [earned.Id] = DateTime.UtcNow }
        );

        MyAchievementsDto result = (await HandleAsync()).Value;

        Assert.Equal(1, result.EarnedCount);
        Assert.Equal(3, result.TotalCount);
    }
}