namespace StackDuel.Application.Commands.Games.LeaveGame;

public sealed record LeaveGameCommand(Guid GameId, Guid RequestedByUserId) : ICommand;