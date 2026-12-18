using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.ProblemPools.AddProblemToPool;

public sealed record AddProblemToPoolCommand(string PoolKey, Guid ProblemId) : ICommand;