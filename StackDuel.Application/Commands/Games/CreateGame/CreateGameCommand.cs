using MediatR;
using StackDuel.Application.Commands;
using StackDuel.Application.Games;

namespace StackDuel.Application.Commands.Games.CreateGame;

public sealed record CreateGameCommand(
    string GameModeKey,
    IReadOnlyList<TrackLanguageSelection> TrackSelections,
    int TimeLimitInSeconds,
    Guid CreatedByUserId,
    bool SkipsEnabled = true
) : ICommand<Guid>;