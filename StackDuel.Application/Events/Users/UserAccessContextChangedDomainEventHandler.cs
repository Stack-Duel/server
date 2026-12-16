using MediatR;
using StackDuel.Application.Services.Users;
using StackDuel.Domain.Users.Events;

namespace StackDuel.Application.Events.Users;

internal sealed class UserAccessContextChangedDomainEventHandler(IUserAccessContextCache userAccessContextCache)
    : INotificationHandler<DomainEventNotification<UserAccessContextChangedDomainEvent>>
{
    public Task Handle(
        DomainEventNotification<UserAccessContextChangedDomainEvent> notification,
        CancellationToken cancellationToken
    )
    {
        userAccessContextCache.Invalidate(notification.DomainEvent.Sub);
        return Task.CompletedTask;
    }
}