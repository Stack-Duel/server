using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Application.Groups.Dtos;
using StackDuel.Application.Queries.Groups.GetGroups;

namespace StackDuel.Api.Tests.Controllers;

public class GroupControllerTests
{
    [Fact]
    public async Task GetGroups_ReturnsTheGroupsFromTheQuery()
    {
        List<GroupDto> groups = [new(Guid.NewGuid(), "admin")];
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetGroupsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<GroupDto>>.Success(groups));

        ActionResult<IReadOnlyList<GroupDto>> result = await ControllerAssert
            .WithHttpContext(new GroupController(mediator.Object))
            .GetGroups(CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(groups, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetGroups_PassesTheCancellationTokenThrough()
    {
        using CancellationTokenSource cts = new();
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetGroupsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<GroupDto>>.Success([]));

        await ControllerAssert.WithHttpContext(new GroupController(mediator.Object)).GetGroups(cts.Token);

        mediator.Verify(x => x.Send(It.IsAny<GetGroupsQuery>(), cts.Token), Times.Once);
    }
}