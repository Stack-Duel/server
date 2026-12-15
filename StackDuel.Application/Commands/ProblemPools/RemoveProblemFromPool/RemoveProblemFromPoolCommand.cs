using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.ProblemPools.RemoveProblemFromPool;

public sealed record RemoveProblemFromPoolCommand(string PoolKey, Guid ProblemId) : ICommand;