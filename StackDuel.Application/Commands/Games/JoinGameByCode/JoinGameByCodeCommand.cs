using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.Games.JoinGameByCode;

public sealed record JoinGameByCodeCommand(string JoinCode, Guid RequestedByUserId) : ICommand<Guid>;