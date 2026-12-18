namespace StackDuel.Application.Images;

public static class AvatarImageLimits
{
    public const int MaxContentBytes = 5 * 1024 * 1024;

    public const int MaxRequestBytes = MaxContentBytes + (8 * 1024);

    public const int BytesPerDecodedPixel = 4;

    public const int MaxDecodedBytes = 48 * 1024 * 1024;

    public const int MaxSourcePixels = MaxDecodedBytes / BytesPerDecodedPixel;

    public const int MaxStoredDimension = 512;

    public const int JpegQuality = 85;
}