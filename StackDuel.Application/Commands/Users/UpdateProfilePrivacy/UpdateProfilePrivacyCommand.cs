using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.Users.UpdateProfilePrivacy;

public sealed record UpdateProfilePrivacyCommand(Guid UserId, bool IsPrivate) : ICommand;