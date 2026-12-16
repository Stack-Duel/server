using Microsoft.AspNetCore.SignalR;
using StackDuel.Application.Notifications;

namespace StackDuel.Api.Hubs;

internal sealed class SignalRAchievementNotificationService(IHubContext<PlayerHub> hubContext)
    : IAchievementNotificationService
{
    public const string AchievementUnlockedMethod = "AchievementUnlocked";

    public Task NotifyAchievementUnlockedAsync(
        Guid userId,
        AchievementUnlockedNotification notification,
        CancellationToken cancellationToken = default
    ) =>
        hubContext
            .Clients.Group(PlayerHub.UserGroupName(userId))
            .SendAsync(AchievementUnlockedMethod, notification, cancellationToken);
}