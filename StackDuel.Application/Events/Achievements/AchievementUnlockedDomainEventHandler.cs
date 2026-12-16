using MediatR;
using Microsoft.Extensions.Logging;
using StackDuel.Application.Achievements;
using StackDuel.Application.Notifications;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Events;

namespace StackDuel.Application.Events.Achievements;

internal sealed partial class AchievementUnlockedDomainEventHandler(
    IAchievementReadRepository achievementReadRepository,
    IAchievementNotificationService achievementNotificationService,
    ILogger<AchievementUnlockedDomainEventHandler> logger
) : INotificationHandler<DomainEventNotification<AchievementUnlockedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<AchievementUnlockedDomainEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var unlocked = notification.DomainEvent;

        AchievementDefinition? definition = await achievementReadRepository.FindDefinitionAsync(
            unlocked.AchievementDefinitionId,
            cancellationToken
        );

        if (definition is null)
        {
            LogMissingDefinition(unlocked.AchievementDefinitionId);
            return;
        }

        try
        {
            await achievementNotificationService.NotifyAchievementUnlockedAsync(
                unlocked.UserId,
                new AchievementUnlockedNotification(
                    definition.Id,
                    definition.Code.Value,
                    definition.Name,
                    definition.Description,
                    definition.Tier.ToString(),
                    definition.IconKey,
                    unlocked.EarnedAt,
                    GrantsTitle: false
                ),
                cancellationToken
            );
        }
        catch (Exception exception)
        {
            LogNotifyFailed(exception, definition.Code.Value, unlocked.UserId);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Achievement definition {AchievementDefinitionId} unlocked but no longer exists; nothing pushed."
    )]
    private partial void LogMissingDefinition(Guid achievementDefinitionId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to push the {AchievementCode} unlock to user {UserId}; the profile still shows it."
    )]
    private partial void LogNotifyFailed(Exception exception, string achievementCode, Guid userId);
}