using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackDuel.Api.Hubs;
using StackDuel.Application.Notifications;
using StackDuel.Application.Queries.Users.GetUserBySub;
using StackDuel.Application.Users.Dtos;

namespace StackDuel.Api.Tests.Hubs;

public class PlayerHubConnectionTests
{
    private static UserDto User(Guid id) => new(id, "auth0|abc", "alice", null, null, false, null, default, null, []);

    private static Mock<IMediator> MediatorReturning(Result<UserDto> result)
    {
        Mock<IMediator> mediator = new();
        mediator.Setup(x => x.Send(It.IsAny<GetUserBySubQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return mediator;
    }

    [Fact]
    public void UserGroupName_IsNamespacedByUserId()
    {
        Guid userId = Guid.NewGuid();

        Assert.Equal($"user:{userId}", PlayerHub.UserGroupName(userId));
    }

    [Fact]
    public async Task OnConnectedAsync_AddsTheResolvedUserToTheirPersonalGroup()
    {
        Guid userId = Guid.NewGuid();
        PlayerHub hub = new(
            MediatorReturning(Result<UserDto>.Success(User(userId))).Object,
            Mock.Of<IGameNotificationService>(),
            NullLogger<PlayerHub>.Instance
        );
        HubTestContext context = new();
        context.AttachTo(hub);

        await hub.OnConnectedAsync();

        context.Groups.Verify(
            x =>
                x.AddToGroupAsync(
                    HubTestContext.ConnectionId,
                    $"user:{userId}",
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task OnConnectedAsync_RejectsTheConnectionWhenTheAccountCannotBeResolved()
    {
        PlayerHub hub = new(
            MediatorReturning(Result<UserDto>.NotFound()).Object,
            Mock.Of<IGameNotificationService>(),
            NullLogger<PlayerHub>.Instance
        );
        HubTestContext context = new();
        context.AttachTo(hub);

        await Assert.ThrowsAsync<HubException>(hub.OnConnectedAsync);

        context.Groups.Verify(
            x => x.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task OnConnectedAsync_RejectsTheConnectionWhenThereIsNoSubjectClaim()
    {
        Mock<IMediator> mediator = new();
        PlayerHub hub = new(
            mediator.Object,
            Mock.Of<IGameNotificationService>(),
            NullLogger<PlayerHub>.Instance
        );
        HubTestContext context = new(sub: null);
        context.AttachTo(hub);

        await Assert.ThrowsAsync<HubException>(hub.OnConnectedAsync);

        mediator.Verify(x => x.Send(It.IsAny<GetUserBySubQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}