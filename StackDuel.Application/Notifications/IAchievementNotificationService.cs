namespace StackDuel.Application.Notifications;

/// <summary>
/// <paramref name="GrantsTitle"/> lets the client stand down when the same unlock also awards a
/// title: a title is the louder reward and announcing both would double-interrupt. Titles do not
/// exist yet (.github#62), so this is always false today and the client path is inert.
/// </summary>
public sealed record AchievementUnlockedNotification(
    Guid AchievementId,
    string Code,
    string Name,
    string Description,
    string Tier,
    string IconKey,
    DateTime EarnedAt,
    bool GrantsTitle
);

public interface IAchievementNotificationService
{
    Task NotifyAchievementUnlockedAsync(
        Guid userId,
        AchievementUnlockedNotification notification,
        CancellationToken cancellationToken = default
    );
}