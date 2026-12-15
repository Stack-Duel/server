using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.Games.JoinGame;

public sealed record JoinGameCommand(Guid GameId, Guid RequestedByUserId) : ICommand;