namespace StackDuel.Application.TestCaseGeneration.Dtos;

public sealed record GenerationTypeDto(string Name, string Kind, IReadOnlyList<string> AllowedConstraintKinds);