namespace StackDuel.Application.Commands.Games.CloseLobby;

public sealed record CloseLobbyCommand(Guid GameId, Guid RequestedByUserId) : ICommand;