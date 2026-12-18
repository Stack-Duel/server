using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Application;
using StackDuel.Application.Commands.Users.UploadUserAvatar;
using StackDuel.Application.Images;

namespace StackDuel.Api.Tests.Controllers;

public class UserControllerAvatarTests
{
    [Fact]
    public async Task UploadAvatar_WithoutAUser_IsUnauthorized()
    {
        Mock<IMediator> mediator = new();

        ActionResult<string> result = await Controller(mediator, new UserContext())
            .UploadAvatar(FileOf(1024, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status401Unauthorized, ControllerAssert.StatusCodeOf(result));
        mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_WithNoFile_IsRejectedWithoutReachingTheService()
    {
        Mock<IMediator> mediator = new();

        ActionResult<string> result = await Controller(mediator).UploadAvatar(null, CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_WithAnEmptyFile_IsRejectedWithoutReachingTheService()
    {
        Mock<IMediator> mediator = new();

        ActionResult<string> result = await Controller(mediator)
            .UploadAvatar(FileOf(0, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_OverTheByteCap_IsRejectedWithoutReachingTheService()
    {
        Mock<IMediator> mediator = new();

        ActionResult<string> result = await Controller(mediator)
            .UploadAvatar(FileOf(AvatarImageLimits.MaxContentBytes + 1, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_AtTheByteCap_ReachesTheService()
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<UploadUserAvatarCommand>(), It.IsAny<CancellationToken>()))
                        .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        ActionResult<string> result = await Controller(mediator)
            .UploadAvatar(FileOf(64, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal("https://storage.example.com/a.png", ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task UploadAvatar_PassesTheFileNameThroughForExtensionChecking()
    {
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<UploadUserAvatarCommand>(), It.IsAny<CancellationToken>()))
                        .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        await Controller(mediator).UploadAvatar(FileOf(32, "holiday.JPEG"), CancellationToken.None);

        mediator.Verify(
            x => x.Send(It.IsAny<UploadUserAvatarCommand>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task UploadAvatar_SendsTheFileContentsToTheService()
    {
        byte[] captured = [];
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<UploadUserAvatarCommand>(), It.IsAny<CancellationToken>()))
                        .Callback<IRequest<Result<string>>, CancellationToken>(
                (command, _) => captured = ((UploadUserAvatarCommand)command).Content
            )
            .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        await Controller(mediator).UploadAvatar(FileOf(48, "selfie.png"), CancellationToken.None);

        Assert.Equal(48, captured.Length);
    }

    private static UserController Controller(Mock<IMediator> mediator, UserContext? context = null) =>
        ControllerAssert.WithHttpContext(
            new UserController(mediator.Object, context ?? ControllerAssert.AuthenticatedContext())
        );

    private static IFormFile FileOf(long length, string fileName)
    {
        var stream = new MemoryStream(new byte[length]);

        Mock<IFormFile> file = new();
        file.SetupGet(x => x.Length).Returns(length);
        file.SetupGet(x => x.FileName).Returns(fileName);
        file.Setup(x => x.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns<Stream, CancellationToken>((target, token) => stream.CopyToAsync(target, token));

        return file.Object;
    }
}