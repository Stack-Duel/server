using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.ProblemPools.ReorderProblemPool;

public sealed record ReorderProblemPoolCommand(string PoolKey, IReadOnlyList<Guid> ProblemIds) : ICommand;