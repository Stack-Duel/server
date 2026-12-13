using Ardalis.Result;
using SkiaSharp;
using StackDuel.Application.Images;
using StackDuel.Infrastructure.Images;
using System.Text;

namespace StackDuel.Infrastructure.Tests.Images;

public class SkiaSharpAvatarImageSanitizerTests
{
    private const string DeviceMake = "StackDuel Test Phone";

    private readonly SkiaSharpAvatarImageSanitizer _sanitizer = new();

    [Fact]
    public void Sanitize_JpegCarryingExif_LeavesNoDeviceStringInTheBytes()
    {
        byte[] original = JpegWithExifDeviceMake();

        Assert.Contains(DeviceMake, Encoding.Latin1.GetString(original));

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(original);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(DeviceMake, Encoding.Latin1.GetString(result.Value.Content));
    }

    [Fact]
    public void Sanitize_JpegCarryingExif_DropsTheExifSegmentEntirely()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithExifDeviceMake());

        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(result.Value.Content));
    }

    [Fact]
    public void Sanitize_ImageLargerThanTheStoredDimension_ScalesItDown()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(1600, 900));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.True(info.Width <= AvatarImageLimits.MaxStoredDimension);
        Assert.True(info.Height <= AvatarImageLimits.MaxStoredDimension);
        Assert.True(info.Width > AvatarImageLimits.MaxStoredDimension / 2);
    }

    [Fact]
    public void Sanitize_ImageLargerThanTheStoredDimension_KeepsTheAspectRatio()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(1600, 800));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.Equal(2d, (double)info.Width / info.Height, 0.05);
    }

    [Fact]
    public void Sanitize_ImageSmallerThanTheStoredDimension_IsNotUpscaled()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(64, 64));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.Equal(64, info.Width);
        Assert.Equal(64, info.Height);
    }

    [Fact]
    public void Sanitize_PixelCountBeyondTheCap_IsRejectedWithoutDecoding()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(PngHeaderClaiming(40_000, 40_000));

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains("megapixels", result.ValidationErrors.Single().ErrorMessage);
    }

    [Fact]
    public void Sanitize_AnimatedWebp_KeepsOnlyOneFrame()
    {
        byte[] animated = AnimatedWebp(frames: 12, width: 200, height: 200);

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(animated);

        Assert.True(result.IsSuccess);

        using var data = SKData.CreateCopy(result.Value.Content);
        using SKCodec codec = SKCodec.Create(data);

        Assert.True(codec.FrameCount <= 1, $"expected a still image, got {codec.FrameCount} frames");
    }

    [Fact]
    public void Sanitize_AnimatedWebp_CostsNoMoreThanOneFrameOfOutput()
    {
        byte[] oneFrame = AnimatedWebp(frames: 1, width: 200, height: 200);
        byte[] manyFrames = AnimatedWebp(frames: 24, width: 200, height: 200);

        int fromOne = _sanitizer.Sanitize(oneFrame).Value.Content.Length;
        int fromMany = _sanitizer.Sanitize(manyFrames).Value.Content.Length;

        Assert.True(
            fromMany <= fromOne * 2,
            $"frame count leaked into the output: {fromOne} bytes vs {fromMany} bytes"
        );
    }

    [Fact]
    public void Sanitize_PngInput_StaysPng()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(100, 100));

        Assert.Equal("image/png", result.Value.ContentType);
        Assert.Equal("image/png", ImageSignature.Detect(result.Value.Content)!.ContentType);
    }

    [Fact]
    public void Sanitize_JpegInput_StaysJpeg()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithExifDeviceMake());

        Assert.Equal("image/jpeg", result.Value.ContentType);
        Assert.Equal("image/jpeg", ImageSignature.Detect(result.Value.Content)!.ContentType);
    }

    [Fact]
    public void Sanitize_WebpInput_StaysWebp()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Encoded(120, 120, SKEncodedImageFormat.Webp));

        Assert.Equal("image/webp", result.Value.ContentType);
        Assert.Equal("image/webp", ImageSignature.Detect(result.Value.Content)!.ContentType);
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

    [Fact]
    public void Sanitize_EmptyContent_IsRejected()
    {
        Assert.Equal(ResultStatus.Invalid, _sanitizer.Sanitize([]).Status);
    }


    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void Sanitize_OrientationThatRotatesAQuarterTurn_SwapsTheAxes(int orientation)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithOrientation(orientation, 800, 600));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.True(info.Height > info.Width, $"expected portrait output, got {info.Width}x{info.Height}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Sanitize_OrientationThatKeepsTheAxes_StaysLandscape(int orientation)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithOrientation(orientation, 800, 600));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.True(info.Width > info.Height, $"expected landscape output, got {info.Width}x{info.Height}");
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void Sanitize_TransposedOrientation_SwapsTheAxes(int orientation)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithOrientation(orientation, 800, 600));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.True(info.Height > info.Width, $"expected portrait output, got {info.Width}x{info.Height}");
    }

    [Fact]
    public void Sanitize_OrientationTag_IsNotCarriedIntoTheOutput()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithOrientation(6, 400, 300));

        using var data = SKData.CreateCopy(result.Value.Content);
        using SKCodec codec = SKCodec.Create(data);

        Assert.True(codec.EncodedOrigin is SKEncodedOrigin.Default or SKEncodedOrigin.TopLeft);
    }


    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Sanitize_EveryOrientation_DrawsTheSourcePixelsSomewhere(int orientation)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithMarkerAndOrientation(orientation, 400, 300));

        Assert.True(result.IsSuccess);
        Assert.True(
            ContainsMarker(result.Value.Content),
            $"orientation {orientation} produced an image with none of the source pixels"
        );
    }

    [Fact]
    public void Sanitize_TransposeOrientation_MovesTheMarkerToTheOppositeCorner()
    {
        byte[] transposed = JpegWithMarkerAndOrientation(5, 400, 300);

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(transposed);

        Assert.Equal(MarkerCorner.BottomLeft, CornerOfMarker(result.Value.Content));
    }

    [Fact]
    public void Sanitize_UprightOrientation_LeavesTheMarkerWhereItWas()
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(JpegWithMarkerAndOrientation(1, 400, 300));

        Assert.Equal(MarkerCorner.TopRight, CornerOfMarker(result.Value.Content));
    }

    private enum MarkerCorner
    {
        None,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    private static bool IsMarker(SKColor color) => color.Red > 150 && color.Green < 110 && color.Blue < 130;

    private static bool ContainsMarker(byte[] content)
    {
        using SKBitmap bitmap = SKBitmap.Decode(content);

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (IsMarker(bitmap.GetPixel(x, y)))
                    return true;
            }
        }

        return false;
    }

    private static MarkerCorner CornerOfMarker(byte[] content)
    {
        using SKBitmap bitmap = SKBitmap.Decode(content);

        int inset = 6;
        int right = bitmap.Width - 1 - inset;
        int bottom = bitmap.Height - 1 - inset;

        if (IsMarker(bitmap.GetPixel(inset, inset)))
            return MarkerCorner.TopLeft;

        if (IsMarker(bitmap.GetPixel(right, inset)))
            return MarkerCorner.TopRight;

        if (IsMarker(bitmap.GetPixel(inset, bottom)))
            return MarkerCorner.BottomLeft;

        if (IsMarker(bitmap.GetPixel(right, bottom)))
            return MarkerCorner.BottomRight;

        return MarkerCorner.None;
    }

    private static byte[] JpegWithMarkerAndOrientation(int orientation, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        using var brush = new SKPaint { Color = SKColors.Crimson };
        canvas.DrawRect(new SKRect(width * 0.7f, 0, width, height * 0.3f), brush);
        canvas.Flush();

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData encoded = image.Encode(SKEncodedImageFormat.Jpeg, 95);

        return WithOrientationSegment(encoded.ToArray(), orientation);
    }

    private static byte[] JpegWithOrientation(int orientation, int width, int height) =>
        WithOrientationSegment(Encoded(width, height, SKEncodedImageFormat.Jpeg), orientation);

    private static byte[] WithOrientationSegment(byte[] jpeg, int orientation)
    {

        var tiff = new List<byte>();
        tiff.AddRange("MM"u8);
        tiff.AddRange([0x00, 0x2A]);
        tiff.AddRange(BigEndian(8));
        tiff.AddRange([0x00, 0x01]);
        tiff.AddRange([0x01, 0x12]);
        tiff.AddRange([0x00, 0x03]);
        tiff.AddRange(BigEndian(1));
        tiff.AddRange([0x00, (byte)orientation, 0x00, 0x00]);
        tiff.AddRange(BigEndian(0));

        var payload = new List<byte>();
        payload.AddRange("Exif"u8);
        payload.AddRange([0x00, 0x00]);
        payload.AddRange(tiff);

        int segmentLength = payload.Count + 2;

        var segment = new List<byte> { 0xFF, 0xE1, (byte)(segmentLength >> 8), (byte)(segmentLength & 0xFF) };
        segment.AddRange(payload);

        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }


    [Fact]
    public void Sanitize_DecodeBudgetIsBoundedByBytesNotJustPixels()
    {
        Assert.Equal(
            AvatarImageLimits.MaxDecodedBytes,
            AvatarImageLimits.MaxSourcePixels * AvatarImageLimits.BytesPerDecodedPixel
        );
    }

    [Fact]
    public void Sanitize_PngJustOverThePixelBudget_IsRejected()
    {
        int edge = (int)Math.Sqrt(AvatarImageLimits.MaxSourcePixels) + 64;

        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(PngHeaderClaiming(edge, edge));

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Theory]
    [InlineData(1030)]
    [InlineData(900)]
    [InlineData(1500)]
    [InlineData(3000)]
    public void Sanitize_JpegWithAwkwardDimensions_FillsTheStoredDimension(int edge)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Encoded(edge, edge, SKEncodedImageFormat.Jpeg));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.Equal(AvatarImageLimits.MaxStoredDimension, Math.Max(info.Width, info.Height));
    }

    [Theory]
    [InlineData(1030)]
    [InlineData(1500)]
    public void Sanitize_PngWithAwkwardDimensions_FillsTheStoredDimension(int edge)
    {
        Result<SanitizedAvatarImage> result = _sanitizer.Sanitize(Png(edge, edge));

        SKImageInfo info = Decode(result.Value.Content);

        Assert.Equal(AvatarImageLimits.MaxStoredDimension, Math.Max(info.Width, info.Height));
    }

    private static SKImageInfo Decode(byte[] content)
    {
        using var data = SKData.CreateCopy(content);
        using SKCodec codec = SKCodec.Create(data);
        return codec.Info;
    }

    private static byte[] Encoded(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.CornflowerBlue);
        canvas.Flush();

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData encoded = image.Encode(format, 90);
        return encoded.ToArray();
    }

    private static byte[] Png(int width, int height) => Encoded(width, height, SKEncodedImageFormat.Png);

    private static byte[] AnimatedWebp(int frames, int width, int height)
    {
        byte[] still = Encoded(width, height, SKEncodedImageFormat.Webp);
        byte[] frameChunk = FirstImageChunk(still);

        var body = new List<byte>();
        body.AddRange("WEBP"u8);

        body.AddRange(Chunk("VP8X"u8, [.. new byte[] { 0x02, 0, 0, 0 }, .. Uint24(width - 1), .. Uint24(height - 1)]));
        body.AddRange(Chunk("ANIM"u8, [0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00]));

        for (int frame = 0; frame < frames; frame++)
        {
            byte[] anmf =
            [
                .. Uint24(0),
                .. Uint24(0),
                .. Uint24(width - 1),
                .. Uint24(height - 1),
                .. Uint24(100),
                0x00,
                .. frameChunk,
            ];

            body.AddRange(Chunk("ANMF"u8, anmf));
        }

        var riff = new List<byte>();
        riff.AddRange("RIFF"u8);
        riff.AddRange(Uint32((uint)body.Count));
        riff.AddRange(body);

        return [.. riff];
    }

    private static byte[] FirstImageChunk(byte[] webp)
    {
        int offset = 12;

        while (offset + 8 <= webp.Length)
        {
            string fourcc = Encoding.ASCII.GetString(webp, offset, 4);
            uint size = BitConverter.ToUInt32(webp, offset + 4);
            int padded = (int)size + ((size % 2 == 1) ? 1 : 0);

            if (fourcc is "VP8 " or "VP8L")
                return webp[offset..(offset + 8 + padded)];

            offset += 8 + padded;
        }

        throw new InvalidOperationException("No VP8 or VP8L chunk in the encoded WebP.");
    }

    private static byte[] Chunk(ReadOnlySpan<byte> fourcc, byte[] payload)
    {
        var chunk = new List<byte>(8 + payload.Length + 1);
        chunk.AddRange(fourcc);
        chunk.AddRange(Uint32((uint)payload.Length));
        chunk.AddRange(payload);

        if (payload.Length % 2 == 1)
            chunk.Add(0x00);

        return [.. chunk];
    }

    private static byte[] Uint24(int value) => [(byte)value, (byte)(value >> 8), (byte)(value >> 16)];

    private static byte[] Uint32(uint value) => BitConverter.GetBytes(value);

    private static byte[] JpegWithExifDeviceMake()
    {
        byte[] jpeg = Encoded(800, 600, SKEncodedImageFormat.Jpeg);
        byte[] exif = BuildExifSegment(DeviceMake);

        var withExif = new List<byte>(jpeg.Length + exif.Length);
        withExif.AddRange(jpeg[..2]);
        withExif.AddRange(exif);
        withExif.AddRange(jpeg[2..]);

        return [.. withExif];
    }

    private static byte[] BuildExifSegment(string make)
    {
        byte[] makeBytes = Encoding.ASCII.GetBytes(make + "\0");

        var tiff = new List<byte>();
        tiff.AddRange("MM"u8);
        tiff.AddRange([0x00, 0x2A]);
        tiff.AddRange([0x00, 0x00, 0x00, 0x08]);
        tiff.AddRange([0x00, 0x01]);
        tiff.AddRange([0x01, 0x0F]);
        tiff.AddRange([0x00, 0x02]);
        tiff.AddRange(BigEndian(makeBytes.Length));
        tiff.AddRange(BigEndian(8 + 2 + 12 + 4));
        tiff.AddRange([0x00, 0x00, 0x00, 0x00]);
        tiff.AddRange(makeBytes);

        var payload = new List<byte>();
        payload.AddRange("Exif"u8);
        payload.AddRange([0x00, 0x00]);
        payload.AddRange(tiff);

        int segmentLength = payload.Count + 2;

        var segment = new List<byte> { 0xFF, 0xE1, (byte)(segmentLength >> 8), (byte)(segmentLength & 0xFF) };
        segment.AddRange(payload);

        return [.. segment];
    }

    private static byte[] BigEndian(int value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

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