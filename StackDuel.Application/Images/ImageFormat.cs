namespace StackDuel.Application.Images;

public sealed record ImageFormat(string ContentType, IReadOnlyList<string> Extensions, Func<byte[], bool> Matches)
{
    public string CanonicalExtension => Extensions[0];

    public bool HasExtension(string extension) =>
        Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
}