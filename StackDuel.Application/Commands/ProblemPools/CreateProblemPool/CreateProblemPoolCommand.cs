using StackDuel.Application.Commands;

namespace StackDuel.Application.Commands.ProblemPools.CreateProblemPool;

public sealed record CreateProblemPoolCommand(string Key, string Name, string? Description) : ICommand<Guid>;