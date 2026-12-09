using Ardalis.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Application;
using StackDuel.Application.Images;
using StackDuel.Application.Services.Users;

namespace StackDuel.Api.Tests.Controllers;

public class UserControllerAvatarTests
{
    [Fact]
    public async Task UploadAvatar_WithoutAUser_IsUnauthorized()
    {
        Mock<IUserService> service = new();

        ActionResult<string> result = await Controller(service, new UserContext())
            .UploadAvatar(FileOf(1024, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status401Unauthorized, ControllerAssert.StatusCodeOf(result));
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_WithNoFile_IsRejectedWithoutReachingTheService()
    {
        Mock<IUserService> service = new();

        ActionResult<string> result = await Controller(service).UploadAvatar(null, CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_WithAnEmptyFile_IsRejectedWithoutReachingTheService()
    {
        Mock<IUserService> service = new();

        ActionResult<string> result = await Controller(service)
            .UploadAvatar(FileOf(0, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_OverTheByteCap_IsRejectedWithoutReachingTheService()
    {
        Mock<IUserService> service = new();

        ActionResult<string> result = await Controller(service)
            .UploadAvatar(FileOf(AvatarImageLimits.MaxContentBytes + 1, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatar_AtTheByteCap_ReachesTheService()
    {
        Mock<IUserService> service = new();
        service
            .Setup(x =>
                x.UploadAvatarAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        ActionResult<string> result = await Controller(service)
            .UploadAvatar(FileOf(64, "selfie.png"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal("https://storage.example.com/a.png", ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task UploadAvatar_PassesTheFileNameThroughForExtensionChecking()
    {
        Mock<IUserService> service = new();
        service
            .Setup(x =>
                x.UploadAvatarAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        await Controller(service).UploadAvatar(FileOf(32, "holiday.JPEG"), CancellationToken.None);

        service.Verify(
            x => x.UploadAvatarAsync(It.IsAny<Guid>(), It.IsAny<byte[]>(), "holiday.JPEG", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task UploadAvatar_SendsTheFileContentsToTheService()
    {
        byte[] captured = [];
        Mock<IUserService> service = new();
        service
            .Setup(x =>
                x.UploadAvatarAsync(
                    It.IsAny<Guid>(),
                    It.IsAny<byte[]>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<Guid, byte[], string?, CancellationToken>((_, content, _, _) => captured = content)
            .ReturnsAsync(Result<string>.Success("https://storage.example.com/a.png"));

        await Controller(service).UploadAvatar(FileOf(48, "selfie.png"), CancellationToken.None);

        Assert.Equal(48, captured.Length);
    }

    private static UserController Controller(Mock<IUserService> service, UserContext? context = null) =>
        ControllerAssert.WithHttpContext(
            new UserController(service.Object, context ?? ControllerAssert.AuthenticatedContext())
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