using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.ProblemPools.AddProblemsToPool;

public sealed record AddProblemsToPoolCommand(
    string PoolKey,
    IReadOnlyList<Guid> ProblemIds,
    bool SelectAllMatching,
    string? Search,
    IReadOnlyList<Guid> ExcludedProblemIds
) : ICommand<int>;