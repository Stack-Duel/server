using Ardalis.Result;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using StackDuel.Application.Images;
using StackDuel.Infrastructure.Images;
using System.Text;

namespace StackDuel.Infrastructure.Tests.Images;

public class ImageSharpAvatarImageSanitizerTests
{
    private readonly ImageSharpAvatarImageSanitizer _sanitizer = new();

    [Fact]
    public void Sanitize_JpegCarryingGpsCoordinates_DropsTheExifProfile()
    {
        byte[] original = JpegWithGpsCoordinates();

        Assert.NotNull(Image.Identify(original).Metadata.ExifProfile);

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(original);

        Assert.True(result.IsSuccess);
        Assert.Null(Image.Identify(result.Value.Content).Metadata.ExifProfile);
    }

    [Fact]
    public void Sanitize_JpegCarryingGpsCoordinates_LeavesNoDeviceStringInTheBytes()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithGpsCoordinates());


        Assert.DoesNotContain(TestDeviceMake, Encoding.ASCII.GetString(result.Value.Content));
    }

    [Fact]
    public void Sanitize_ImageLargerThanTheStoredDimension_ScalesItDown()
    {
        byte[] oversized = Png(1600, 900);

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(oversized);

        ImageInfo sanitized = Image.Identify(result.Value.Content);

        Assert.Equal(AvatarImageLimits.MaxStoredDimension, sanitized.Width);
        Assert.True(sanitized.Height <= AvatarImageLimits.MaxStoredDimension);
    }

    [Fact]
    public void Sanitize_ImageLargerThanTheStoredDimension_KeepsTheAspectRatio()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(1600, 800));

        ImageInfo sanitized = Image.Identify(result.Value.Content);

        Assert.Equal(2d, (double)sanitized.Width / sanitized.Height, 0.01);
    }

    [Fact]
    public void Sanitize_ImageSmallerThanTheStoredDimension_IsNotUpscaled()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(64, 64));

        ImageInfo sanitized = Image.Identify(result.Value.Content);

        Assert.Equal(64, sanitized.Width);
        Assert.Equal(64, sanitized.Height);
    }

    [Fact]
    public void Sanitize_PixelCountBeyondTheCap_IsRejectedWithoutDecoding()
    {
        byte[] bomb = PngHeaderClaiming(40_000, 40_000);

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(bomb);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains("megapixels", result.ValidationErrors.Single().ErrorMessage);
    }

    [Fact]
    public void Sanitize_PngInput_StaysPng()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(100, 100));

        Assert.Equal("image/png", result.Value.ContentType);
        Assert.NotNull(ImageSignature.Detect(result.Value.Content));
        Assert.Equal("image/png", ImageSignature.Detect(result.Value.Content)!.ContentType);
    }

    [Fact]
    public void Sanitize_JpegInput_StaysJpeg()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithGpsCoordinates());

        Assert.Equal("image/jpeg", result.Value.ContentType);
        Assert.Equal("image/jpeg", ImageSignature.Detect(result.Value.Content)!.ContentType);
    }

    [Fact]
    public void Sanitize_BytesThatAreNotAnImage_IsRejected()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize("<script>alert(1)</script>"u8.ToArray());

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public void Sanitize_PngSignatureFollowedByGarbage_IsRejected()
    {
        byte[] truncated = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(truncated);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    private const string TestDeviceMake = "StackDuel Test Phone";

    private static byte[] JpegWithGpsCoordinates()
    {
        using var image = new Image<Rgba32>(800, 600);

        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitude, [new Rational(37), new Rational(46), new Rational(30)]);
        exif.SetValue(ExifTag.GPSLongitude, [new Rational(122), new Rational(25), new Rational(10)]);
        exif.SetValue(ExifTag.Make, TestDeviceMake);
        image.Metadata.ExifProfile = exif;

        using var output = new MemoryStream();
        image.Save(output, new JpegEncoder());
        return output.ToArray();
    }

    private static byte[] Png(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height);
        using var output = new MemoryStream();
        image.Save(output, new PngEncoder());
        return output.ToArray();
    }

    private static byte[] PngHeaderClaiming(int width, int height)
    {
        byte[] png = Png(1, 1);

        WriteBigEndian(png, 16, width);
        WriteBigEndian(png, 20, height);
        WriteBigEndian(png, 29, (int)Crc32(png, 12, 17));

        return png;
    }

    private static void WriteBigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint Crc32(byte[] buffer, int offset, int length)
    {
        uint crc = 0xFFFFFFFF;

        for (int i = offset; i < offset + length; i++)
        {
            crc ^= buffer[i];

            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFF;
    }
}