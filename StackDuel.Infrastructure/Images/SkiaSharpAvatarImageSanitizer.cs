using Ardalis.Result;
using SkiaSharp;
using StackDuel.Application.Images;
using StackDuel.Application.Services.Users;

namespace StackDuel.Infrastructure.Images;

internal sealed class SkiaSharpAvatarImageSanitizer : IAvatarImageSanitizer
{
    private const string ContentField = "Content";

    public Result<SanitizedAvatarImage> Sanitize(byte[] content)
    {
        ImageFormat? declaredFormat = ImageSignature.Detect(content);

        if (declaredFormat is null)
            return Unreadable();

        using var data = SKData.CreateCopy(content);
        using SKCodec? codec = SKCodec.Create(data);

        if (codec is null)
            return Unreadable();

        if (ExceedsPixelBudget(codec.Info))
            return TooManyPixels();

        using SKBitmap? decoded = DecodeFirstFrameScaledToFit(codec);

        if (decoded is null)
            return Unreadable();

        using SKBitmap bounded = ResizeToFit(decoded);
        using SKBitmap oriented = ApplyEncodedOrigin(bounded, codec.EncodedOrigin);
        using SKImage image = SKImage.FromBitmap(oriented);
        using SKData encoded = image.Encode(EncodedFormatFor(declaredFormat.ContentType), AvatarImageLimits.JpegQuality);

        if (encoded is null || encoded.Size == 0)
            return Unreadable();

        return Result<SanitizedAvatarImage>.Success(
            new SanitizedAvatarImage(encoded.ToArray(), declaredFormat.ContentType)
        );
    }

    private static bool ExceedsPixelBudget(SKImageInfo info) =>
        (long)info.Width * info.Height > AvatarImageLimits.MaxSourcePixels;

    private static SKBitmap? DecodeFirstFrameScaledToFit(SKCodec codec)
    {
        SKImageInfo target = codec.Info.WithSize(ScaledDimensions(codec));
        target = target.WithColorType(SKColorType.Bgra8888).WithAlphaType(SKAlphaType.Premul);

        var bitmap = new SKBitmap(target);

        SKCodecResult result = codec.GetPixels(target, bitmap.GetPixels(), new SKCodecOptions(0));

        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            return null;
        }

        return bitmap;
    }

    private static SKBitmap ResizeToFit(SKBitmap source)
    {
        int longestEdge = Math.Max(source.Width, source.Height);

        if (longestEdge <= AvatarImageLimits.MaxStoredDimension)
            return source.Copy();

        float scale = (float)AvatarImageLimits.MaxStoredDimension / longestEdge;
        var info = new SKImageInfo(
            Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(source.Height * scale)),
            source.ColorType,
            source.AlphaType
        );

        var resized = new SKBitmap(info);

        if (!source.ScalePixels(resized.PeekPixels(), new SKSamplingOptions(SKCubicResampler.Mitchell)))
        {
            resized.Dispose();
            return source.Copy();
        }

        return resized;
    }

    private static SKSizeI ScaledDimensions(SKCodec codec)
    {
        int longestEdge = Math.Max(codec.Info.Width, codec.Info.Height);

        if (longestEdge <= AvatarImageLimits.MaxStoredDimension)
            return new SKSizeI(codec.Info.Width, codec.Info.Height);

        return SmallestSupportedSizeThatStillCoversTheStoredDimension(codec);
    }

    private static SKSizeI SmallestSupportedSizeThatStillCoversTheStoredDimension(SKCodec codec)
    {
        for (int eighths = 1; eighths <= 8; eighths++)
        {
            SKSizeI candidate = codec.GetScaledDimensions(eighths / 8f);

            if (Math.Max(candidate.Width, candidate.Height) >= AvatarImageLimits.MaxStoredDimension)
                return new SKSizeI(Math.Max(1, candidate.Width), Math.Max(1, candidate.Height));
        }

        return new SKSizeI(codec.Info.Width, codec.Info.Height);
    }

    private static SKBitmap ApplyEncodedOrigin(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.Default or SKEncodedOrigin.TopLeft)
            return source.Copy();

        bool swapsAxes = origin
            is SKEncodedOrigin.LeftTop
                or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom
                or SKEncodedOrigin.LeftBottom;

        int width = swapsAxes ? source.Height : source.Width;
        int height = swapsAxes ? source.Width : source.Height;

        var rotated = new SKBitmap(width, height, source.ColorType, source.AlphaType);

        using var canvas = new SKCanvas(rotated);
        canvas.SetMatrix(MatrixFor(origin, source.Width, source.Height));
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();

        return rotated;
    }

    private static SKMatrix MatrixFor(SKEncodedOrigin origin, int width, int height) =>
        origin switch
        {
            SKEncodedOrigin.TopRight => SKMatrix.CreateScale(-1, 1).PostConcat(SKMatrix.CreateTranslation(width, 0)),
            SKEncodedOrigin.BottomRight => SKMatrix.CreateRotationDegrees(180, width / 2f, height / 2f),
            SKEncodedOrigin.BottomLeft => SKMatrix.CreateScale(1, -1).PostConcat(SKMatrix.CreateTranslation(0, height)),
            SKEncodedOrigin.LeftTop => SKMatrix.CreateRotationDegrees(90).PostConcat(SKMatrix.CreateScale(-1, 1)),
            SKEncodedOrigin.RightTop => SKMatrix.CreateRotationDegrees(90).PostConcat(SKMatrix.CreateTranslation(height, 0)),
            SKEncodedOrigin.RightBottom => SKMatrix
                .CreateRotationDegrees(270)
                .PostConcat(SKMatrix.CreateScale(-1, 1))
                .PostConcat(SKMatrix.CreateTranslation(height, width)),
            SKEncodedOrigin.LeftBottom => SKMatrix
                .CreateRotationDegrees(270)
                .PostConcat(SKMatrix.CreateTranslation(0, width)),
            _ => SKMatrix.Identity,
        };

    private static SKEncodedImageFormat EncodedFormatFor(string contentType) =>
        contentType switch
        {
            "image/png" => SKEncodedImageFormat.Png,
            "image/jpeg" => SKEncodedImageFormat.Jpeg,
            "image/webp" => SKEncodedImageFormat.Webp,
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