using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.DailyChallenges.UpdateDailyChallenge;

public sealed record UpdateDailyChallengeCommand(DateOnly Date, Guid ProblemId) : ICommand;