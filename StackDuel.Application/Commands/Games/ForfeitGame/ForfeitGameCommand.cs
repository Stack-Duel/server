namespace StackDuel.Application.Commands.Games.ForfeitGame;

public sealed record ForfeitGameCommand(Guid GameId, Guid RequestedByUserId) : ICommand;