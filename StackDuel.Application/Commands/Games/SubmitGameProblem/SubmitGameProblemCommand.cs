namespace StackDuel.Application.Commands.Games.SubmitGameProblem;

public sealed record SubmitGameProblemCommand(
    Guid GameId,
    Guid ProblemId,
    Guid ProblemSetupId,
    string Code,
    Guid RequestedByUserId
) : ICommand<Guid>;