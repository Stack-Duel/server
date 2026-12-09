using Ardalis.Result;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using StackDuel.Application.Images;
using StackDuel.Application.Services.Users;

namespace StackDuel.Infrastructure.Images;

internal sealed class ImageSharpAvatarImageSanitizer : IAvatarImageSanitizer
{
    private const string ContentField = "Content";

    public Result<SanitizedAvatarImage> Sanitize(byte[] content)
    {
        ImageFormat? declaredFormat = ImageSignature.Detect(content);

        if (declaredFormat is null)
            return Unreadable();

        ImageInfo info;

        try
        {
            info = Image.Identify(content);
        }
        catch (Exception)
        {
            return Unreadable();
        }

        if ((long)info.Width * info.Height > AvatarImageLimits.MaxSourcePixels)
            return TooManyPixels();

        try
        {
            return Reencode(content, declaredFormat, info);
        }
        catch (Exception)
        {
            return Unreadable();
        }
    }

    private static Result<SanitizedAvatarImage> Reencode(
        byte[] content,
        ImageFormat declaredFormat,
        ImageInfo info
    )
    {
        DecoderOptions decoderOptions = ExceedsStoredDimension(info)
            ? new DecoderOptions
            {
                TargetSize = new Size(
                    AvatarImageLimits.MaxStoredDimension,
                    AvatarImageLimits.MaxStoredDimension
                ),
            }
            : new DecoderOptions();

        using Image image = Image.Load(decoderOptions, content);

        image.Mutate(context =>
            context.AutoOrient().Resize(BoundingBoxWithinStoredDimension(image.Width, image.Height))
        );

        DiscardMetadataThatIdentifiesTheUploader(image);

        using var output = new MemoryStream();
        image.Save(output, EncoderFor(declaredFormat.ContentType));

        return Result<SanitizedAvatarImage>.Success(
            new SanitizedAvatarImage(output.ToArray(), declaredFormat.ContentType)
        );
    }

    private static bool ExceedsStoredDimension(ImageInfo info) =>
        info.Width > AvatarImageLimits.MaxStoredDimension || info.Height > AvatarImageLimits.MaxStoredDimension;

    private static ResizeOptions BoundingBoxWithinStoredDimension(int width, int height) =>
        new()
        {
            Mode = ResizeMode.Max,
            Size = new Size(
                Math.Min(width, AvatarImageLimits.MaxStoredDimension),
                Math.Min(height, AvatarImageLimits.MaxStoredDimension)
            ),
        };

    private static void DiscardMetadataThatIdentifiesTheUploader(Image image)
    {
        image.Metadata.ExifProfile = null;
        image.Metadata.IptcProfile = null;
        image.Metadata.XmpProfile = null;

        foreach (ImageFrame frame in image.Frames)
        {
            frame.Metadata.ExifProfile = null;
            frame.Metadata.XmpProfile = null;
        }
    }

    private static IImageEncoder EncoderFor(string contentType) =>
        contentType switch
        {
            "image/png" => new PngEncoder(),
            "image/jpeg" => new JpegEncoder { Quality = AvatarImageLimits.JpegQuality },
            "image/webp" => new WebpEncoder(),
            _ => throw new NotSupportedException($"No encoder is configured for {contentType}."),
        };

    private static Result<SanitizedAvatarImage> Unreadable() =>
        Result<SanitizedAvatarImage>.Invalid(
            new ValidationError(ContentField, "Image could not be read as a PNG, JPEG or WebP.")
        );

    private static Result<SanitizedAvatarImage> TooManyPixels() =>
        Result<SanitizedAvatarImage>.Invalid(
            new ValidationError(
                ContentField,
                $"Image resolution must be {AvatarImageLimits.MaxSourcePixels / 1_000_000} megapixels or smaller."
            )
        );
}