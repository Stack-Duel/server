using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Api.Requests.Leaderboard;
using StackDuel.Application.Leaderboards.Dtos;
using StackDuel.Application.Pagination;
using StackDuel.Application.Queries.Leaderboards.GetLeaderboard;
using StackDuel.Application.Queries.Leaderboards.GetMyLeaderboardEntry;

namespace StackDuel.Api.Tests.Controllers;

public class LeaderboardControllerTests
{
    private static Mock<IMediator> MediatorReturningPage(PageResult<LeaderboardEntryDto>? page = null)
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetLeaderboardQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                Result<PageResult<LeaderboardEntryDto>>.Success(page ?? ControllerAssert.Page<LeaderboardEntryDto>())
            );
        return mediator;
    }

    [Fact]
    public async Task GetLeaderboard_ReturnsThePageFromTheQuery()
    {
        PageResult<LeaderboardEntryDto> page = ControllerAssert.Page<LeaderboardEntryDto>();
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(MediatorReturningPage(page).Object, ControllerAssert.AnonymousContext())
        );

        ActionResult<PageResult<LeaderboardEntryDto>> result = await controller.GetLeaderboard(
            new GetLeaderboardRequest("duel", 300, 1, 20),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Same(page, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetLeaderboard_ForwardsTheQueryStringParameters()
    {
        Mock<IMediator> mediator = MediatorReturningPage();
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(mediator.Object, ControllerAssert.AnonymousContext())
        );

        await controller.GetLeaderboard(new GetLeaderboardRequest("solo-rush", 600, 2, 25), CancellationToken.None);

        mediator.Verify(
            x =>
                x.Send(
                    It.Is<GetLeaderboardQuery>(q =>
                        q.GameModeKey == "solo-rush"
                        && q.TimeLimitInSeconds == 600
                        && q.PaginationRequest.Page == 2
                        && q.PaginationRequest.Size == 25
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task GetLeaderboard_Anonymously_AsksWithoutARequestingUser()
    {
        Mock<IMediator> mediator = MediatorReturningPage();
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(mediator.Object, ControllerAssert.AnonymousContext())
        );

        await controller.GetLeaderboard(new GetLeaderboardRequest("duel", 300, 1, 20), CancellationToken.None);

        mediator.Verify(
            x =>
                x.Send(
                    It.Is<GetLeaderboardQuery>(q => q.RequestedByUserId == null),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task GetLeaderboard_SignedIn_PassesTheCallersUserIdSoTheirRowCanBeMarked()
    {
        Guid userId = Guid.NewGuid();
        Mock<IMediator> mediator = MediatorReturningPage();
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(mediator.Object, ControllerAssert.AuthenticatedContext(userId))
        );

        await controller.GetLeaderboard(new GetLeaderboardRequest("duel", 300, 1, 20), CancellationToken.None);

        mediator.Verify(
            x =>
                x.Send(
                    It.Is<GetLeaderboardQuery>(q => q.RequestedByUserId == userId),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task GetMyLeaderboardEntry_Anonymously_IsUnauthorizedAndNeverCallsTheService()
    {
        Mock<IMediator> mediator = new();
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(mediator.Object, ControllerAssert.AnonymousContext())
        );

        ActionResult<MyLeaderboardEntryDto> result = await controller.GetMyLeaderboardEntry(
            new GetMyLeaderboardEntryRequest("duel", 300),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status401Unauthorized, ControllerAssert.StatusCodeOf(result));
        mediator.Verify(
            x =>
                x.Send(It.IsAny<GetMyLeaderboardEntryQuery>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task GetMyLeaderboardEntry_SignedIn_AsksForThatUsersEntry()
    {
        Guid userId = Guid.NewGuid();
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetMyLeaderboardEntryQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<MyLeaderboardEntryDto>.NotFound());
        LeaderboardController controller = ControllerAssert.WithHttpContext(
            new LeaderboardController(mediator.Object, ControllerAssert.AuthenticatedContext(userId))
        );

        ActionResult<MyLeaderboardEntryDto> result = await controller.GetMyLeaderboardEntry(
            new GetMyLeaderboardEntryRequest("duel", 300),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
        mediator.Verify(
            x =>
                x.Send(
                    It.Is<GetMyLeaderboardEntryQuery>(q =>
                        q.GameModeKey == "duel" && q.TimeLimitInSeconds == 300 && q.UserId == userId
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}