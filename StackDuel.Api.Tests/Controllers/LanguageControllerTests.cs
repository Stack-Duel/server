using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Application.Languages.Dtos;
using StackDuel.Application.Queries.Languages.GetLanguages;

namespace StackDuel.Api.Tests.Controllers;

public class LanguageControllerTests
{
    [Fact]
    public async Task GetLanguages_ReturnsTheLanguagesFromTheQuery()
    {
        List<LanguageDto> languages = [new(Guid.NewGuid(), "Python", [new LanguageVersionDto(Guid.NewGuid(), "3.12")])];
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetLanguagesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<LanguageDto>>.Success(languages));

        ActionResult<IReadOnlyList<LanguageDto>> result = await ControllerAssert
            .WithHttpContext(new LanguageController(mediator.Object))
            .GetLanguages(CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(languages, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetLanguages_PassesTheCancellationTokenThrough()
    {
        using CancellationTokenSource cts = new();
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetLanguagesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<LanguageDto>>.Success([]));

        await ControllerAssert.WithHttpContext(new LanguageController(mediator.Object)).GetLanguages(cts.Token);

        mediator.Verify(x => x.Send(It.IsAny<GetLanguagesQuery>(), cts.Token), Times.Once);
    }

    [Fact]
    public async Task GetLanguages_QueryFailure_IsSurfacedAsAnErrorStatus()
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetLanguagesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<LanguageDto>>.NotFound());

        ActionResult<IReadOnlyList<LanguageDto>> result = await ControllerAssert
            .WithHttpContext(new LanguageController(mediator.Object))
            .GetLanguages(CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }
}