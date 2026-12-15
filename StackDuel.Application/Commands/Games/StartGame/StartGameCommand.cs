using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.Games.StartGame;

public sealed record StartGameCommand(Guid GameId, Guid RequestedByUserId) : ICommand;