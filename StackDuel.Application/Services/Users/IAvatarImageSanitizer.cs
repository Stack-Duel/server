using Ardalis.Result;
using StackDuel.Application.Images;

namespace StackDuel.Application.Services.Users;

public interface IAvatarImageSanitizer
{
    Result<SanitizedAvatarImage> Sanitize(byte[] content);
}