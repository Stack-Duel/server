using FluentValidation.Results;
using StackDuel.Application.Images;
using UploadUserAvatarCommand = StackDuel.Application.Commands.Users.UploadUserAvatar.UploadUserAvatarCommand;
using UploadUserAvatarValidator = StackDuel.Application.Commands.Users.UploadUserAvatar.UploadUserAvatarValidator;

namespace StackDuel.Application.Tests.Commands.Users.UploadUserAvatar;

public class UploadUserAvatarValidatorTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0, 0, 0];
    private static readonly byte[] WebpBytes = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8];

    private readonly UploadUserAvatarValidator _validator = new();

    [Theory]
    [InlineData("avatar.png")]
    [InlineData("avatar.PNG")]
    [InlineData("my.profile.picture.png")]
    public void Validate_PermittedExtensionMatchingContent_Passes(string fileName)
    {
        Assert.True(Validate(PngBytes, fileName).IsValid);
    }

    [Theory]
    [InlineData("avatar.jpg")]
    [InlineData("avatar.jpeg")]
    public void Validate_BothJpegExtensions_Pass(string fileName)
    {
        Assert.True(Validate(JpegBytes, fileName).IsValid);
    }

    [Fact]
    public void Validate_WebpExtension_Passes()
    {
        Assert.True(Validate(WebpBytes, "avatar.webp").IsValid);
    }

    [Theory]
    [InlineData("payload.svg")]
    [InlineData("payload.html")]
    [InlineData("payload.exe")]
    [InlineData("payload.gif")]
    [InlineData("payload.php")]
    public void Validate_ExtensionOutsideTheAllowlist_Fails(string fileName)
    {
        ValidationResult result = Validate(PngBytes, fileName);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UploadUserAvatarCommand.FileName));
    }

    [Fact]
    public void Validate_PngExtensionOnJpegContent_Fails()
    {
        ValidationResult result = Validate(JpegBytes, "actually-a-jpeg.png");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("does not match"));
    }

    [Fact]
    public void Validate_DoubleExtensionEndingInAnImage_UsesOnlyTheLastExtension()
    {
        Assert.True(Validate(PngBytes, "payload.php.png").IsValid);
    }

    [Fact]
    public void Validate_PathTraversalInTheFileName_IsJudgedOnItsExtensionAlone()
    {
        Assert.True(Validate(PngBytes, "../../../etc/passwd.png").IsValid);
    }

    [Fact]
    public void Validate_ContentThatIsNotAnImage_Fails()
    {
        Assert.False(Validate("<script>alert(1)</script>"u8.ToArray(), "avatar.png").IsValid);
    }

    [Fact]
    public void Validate_ContentOverTheByteCap_Fails()
    {
        byte[] oversized = new byte[AvatarImageLimits.MaxContentBytes + 1];
        PngBytes.CopyTo(oversized, 0);

        Assert.False(Validate(oversized, "avatar.png").IsValid);
    }

    [Fact]
    public void Validate_EmptyUserId_Fails()
    {
        var command = new UploadUserAvatarCommand(Guid.Empty, PngBytes, "avatar.png");

        Assert.False(_validator.Validate(command).IsValid);
    }


    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("blob")]
    [InlineData("noextension")]
    [InlineData(null)]
    public void Validate_NoFileNameAtAll_StillPassesOnValidBytes(string? fileName)
    {
        Assert.True(Validate(PngBytes, fileName).IsValid);
    }

    [Fact]
    public void Validate_NoFileNameAndInvalidBytes_StillFails()
    {
        Assert.False(Validate("<svg />"u8.ToArray(), null).IsValid);
    }

    [Fact]
    public void Validate_NoFileNameAndOversizedBytes_StillFails()
    {
        byte[] oversized = new byte[AvatarImageLimits.MaxContentBytes + 1];
        PngBytes.CopyTo(oversized, 0);

        Assert.False(Validate(oversized, "blob").IsValid);
    }

    private ValidationResult Validate(byte[] content, string? fileName) =>
        _validator.Validate(new UploadUserAvatarCommand(Guid.NewGuid(), content, fileName));
}