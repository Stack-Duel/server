using Ardalis.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MediatR;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Application.Dashboard.Dtos;
using StackDuel.Application.Queries.Dashboard.GetAdminDashboardStats;
using StackDuel.Application.Queries.Dashboard.GetMyDashboardStats;

namespace StackDuel.Api.Tests.Controllers;

public class DashboardControllerTests
{
    [Fact]
    public async Task GetAdminDashboardStats_ReturnsTheServicesStats()
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetAdminDashboardStatsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<AdminDashboardStatsDto>.NotFound());

        ActionResult<AdminDashboardStatsDto> result = await ControllerAssert
            .WithHttpContext(new DashboardController(mediator.Object, ControllerAssert.AnonymousContext()))
            .GetAdminDashboardStats(CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task GetAdminDashboardStats_AsksForAThirtyDayNewUserWindow()
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetAdminDashboardStatsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<AdminDashboardStatsDto>.NotFound());

        await ControllerAssert
            .WithHttpContext(new DashboardController(mediator.Object, ControllerAssert.AnonymousContext()))
            .GetAdminDashboardStats(CancellationToken.None);

        mediator.Verify(x => x.Send(It.Is<GetAdminDashboardStatsQuery>(q => q.NewUsersDays == 30), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMyDashboardStats_ReturnsTheServicesStatsForTheCurrentUser()
    {
        Guid userId = Guid.NewGuid();
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.Is<GetMyDashboardStatsQuery>(q => q.UserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new UserDashboardStatsDto(4, 3, 7)));

        ActionResult<UserDashboardStatsDto> result = await ControllerAssert
            .WithHttpContext(new DashboardController(mediator.Object, ControllerAssert.AuthenticatedContext(userId)))
            .GetMyDashboardStats(CancellationToken.None);

        Assert.Equal(new UserDashboardStatsDto(4, 3, 7), ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetMyDashboardStats_IsUnauthorizedWithoutASignedInUser()
    {
        Mock<IMediator> mediator = new();

        ActionResult<UserDashboardStatsDto> result = await ControllerAssert
            .WithHttpContext(new DashboardController(mediator.Object, ControllerAssert.AnonymousContext()))
            .GetMyDashboardStats(CancellationToken.None);

        Assert.Equal(StatusCodes.Status401Unauthorized, ControllerAssert.StatusCodeOf(result));
        mediator.Verify(
            x => x.Send(It.IsAny<GetMyDashboardStatsQuery>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }
}