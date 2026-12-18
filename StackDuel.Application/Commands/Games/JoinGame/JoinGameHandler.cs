using Ardalis.Result;
using FluentValidation;
using StackDuel.Application.Games;

namespace StackDuel.Application.Commands.Games.JoinGame;

internal sealed class JoinGameHandler(IGameJoiner gameJoiner)
    : ICommandHandler<JoinGameCommand>
{
    public async Task<Result> Handle(
        JoinGameCommand request,
        CancellationToken cancellationToken
    ) => await gameJoiner.JoinAsync(request.GameId, request.RequestedByUserId, cancellationToken);
}