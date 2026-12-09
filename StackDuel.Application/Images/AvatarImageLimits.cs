namespace StackDuel.Application.Images;

public static class AvatarImageLimits
{
    public const int MaxContentBytes = 5 * 1024 * 1024;

    public const int MaxRequestBytes = MaxContentBytes + (8 * 1024);

    public const int MaxSourcePixels = 30_000_000;

    public const int MaxStoredDimension = 512;

    public const int JpegQuality = 85;
}