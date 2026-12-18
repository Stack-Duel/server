using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackDuel.Application.Achievements;
using StackDuel.Application.Events;
using StackDuel.Application.Events.Achievements;
using StackDuel.Application.Notifications;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Enums;
using StackDuel.Domain.Achievements.Events;
using StackDuel.Domain.Achievements.ValueObjects;

namespace StackDuel.Application.Tests.Events.Achievements;

public class AchievementUnlockedDomainEventHandlerTests
{
    private readonly Mock<IAchievementReadRepository> _achievementReadRepository = new();
    private readonly Mock<IAchievementNotificationService> _notificationService = new();

    private readonly Guid _userId = Guid.NewGuid();
    private readonly DateTime _earnedAt = new(2026, 12, 16, 9, 30, 0, DateTimeKind.Utc);

    private static AchievementDefinition Definition() =>
        AchievementDefinition.CreateThreshold(
            new AchievementCode("ten-solves"),
            "Centurion",
            "Solve 100 problems",
            AchievementCategory.Solving,
            AchievementTier.Gold,
            "centurion",
            isSecret: false,
            AchievementStat.AcceptedSolveCount,
            100
        );

    private AchievementUnlockedDomainEventHandler Handler() =>
        new(
            _achievementReadRepository.Object,
            _notificationService.Object,
            NullLogger<AchievementUnlockedDomainEventHandler>.Instance
        );

    private DomainEventNotification<AchievementUnlockedDomainEvent> Unlocked(Guid definitionId) =>
        new(new AchievementUnlockedDomainEvent(_userId, definitionId, Guid.NewGuid(), _earnedAt));

    private void StubDefinition(AchievementDefinition? definition, Guid definitionId) =>
        _achievementReadRepository
            .Setup(x => x.FindDefinitionAsync(definitionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(definition);

    [Fact]
    public async Task Handle_PushesTheUnlockToThePlayerWhoEarnedIt()
    {
        AchievementDefinition definition = Definition();
        StubDefinition(definition, definition.Id);

        await Handler().Handle(Unlocked(definition.Id), CancellationToken.None);

        _notificationService.Verify(
            x =>
                x.NotifyAchievementUnlockedAsync(
                    _userId,
                    It.Is<AchievementUnlockedNotification>(n =>
                        n.AchievementId == definition.Id
                        && n.Code == "ten-solves"
                        && n.Name == "Centurion"
                        && n.Tier == "Gold"
                        && n.EarnedAt == _earnedAt
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_DoesNotClaimATitleUntilTitlesExist()
    {
        AchievementDefinition definition = Definition();
        StubDefinition(definition, definition.Id);

        await Handler().Handle(Unlocked(definition.Id), CancellationToken.None);

        _notificationService.Verify(
            x =>
                x.NotifyAchievementUnlockedAsync(
                    It.IsAny<Guid>(),
                    It.Is<AchievementUnlockedNotification>(n => !n.GrantsTitle),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_DefinitionNoLongerExists_PushesNothing()
    {
        Guid definitionId = Guid.NewGuid();
        StubDefinition(null, definitionId);

        await Handler().Handle(Unlocked(definitionId), CancellationToken.None);

        _notificationService.Verify(
            x =>
                x.NotifyAchievementUnlockedAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<AchievementUnlockedNotification>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_PushFails_IsSwallowedBecauseTheProfileStillShowsIt()
    {
        AchievementDefinition definition = Definition();
        StubDefinition(definition, definition.Id);
        _notificationService
            .Setup(x =>
                x.NotifyAchievementUnlockedAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<AchievementUnlockedNotification>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("hub is down"));

        Exception? thrown = await Record.ExceptionAsync(() =>
            Handler().Handle(Unlocked(definition.Id), CancellationToken.None)
        );

        Assert.Null(thrown);
        _notificationService.Verify(
            x =>
                x.NotifyAchievementUnlockedAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<AchievementUnlockedNotification>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}