using Microsoft.AspNetCore.SignalR;
using StackDuel.Application.Notifications;

namespace StackDuel.Api.Hubs;

internal sealed class SignalRSubmissionNotificationService(IHubContext<PlayerHub> hubContext)
    : ISubmissionNotificationService
{
    public const string SubmissionCompletedMethod = "SubmissionCompleted";

    public Task NotifySubmissionCompletedAsync(
        Guid userId,
        Guid submissionId
    )
    {
        var payload = new { submissionId };
        return hubContext
            .Clients.Group(PlayerHub.UserGroupName(userId))
            .SendAsync(SubmissionCompletedMethod, payload);
    }
}