using StackDuel.Domain.Problems.ValueObjects;

namespace StackDuel.Application.Problems;

public static class ProblemConstraintDescriptions
{
    public static IReadOnlyList<string> For(ProblemGenerationSpec? spec)
    {
        if (spec is null)
            return [];

        return
        [
            .. spec.Parameters.SelectMany(parameter =>
                parameter.Constraints.Select(constraint => constraint.Describe(parameter.Name))
                    .Where(description => !string.IsNullOrWhiteSpace(description))
                    .Select(description => description!)
            ),
        ];
    }
}