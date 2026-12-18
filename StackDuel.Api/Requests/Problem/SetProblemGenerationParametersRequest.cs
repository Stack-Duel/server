using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using System.Text.Json.Serialization;

namespace StackDuel.Api.Requests.Problem;

public sealed record GenerationConstraintRequestItem(
    string Kind,
    double? Min,
    double? Max,
    string? Chars,
    string? Direction
)
{
    private const string Descending = "descending";

    public GenerationConstraint ToConstraint() =>
        Kind switch
        {
            GenerationConstraintKinds.Range => new RangeConstraint(Min, Max),
            GenerationConstraintKinds.Length => new LengthConstraint(ToInt(Min), ToInt(Max)),
            GenerationConstraintKinds.Charset => new CharsetConstraint(Chars),
            GenerationConstraintKinds.Distinct => new DistinctConstraint(),
            GenerationConstraintKinds.Sorted => new SortedConstraint(
                string.Equals(Direction, Descending, StringComparison.OrdinalIgnoreCase)
                    ? SortDirection.Descending
                    : SortDirection.Ascending
            ),
            _ => new UnknownConstraint(Kind),
        };

    private static int? ToInt(double? value) =>
        value is null || value < int.MinValue || value > int.MaxValue ? null : (int)value.Value;
}

public sealed record GenerationParameterRequestItem(
    string Name,
    string ValueType,
    IReadOnlyList<GenerationConstraintRequestItem>? Constraints
)
{
    public GenerationParameterSpec ToSpec() =>
        new(Name, ValueType, [.. (Constraints ?? []).Select(constraint => constraint.ToConstraint())]);
}

public sealed record SetProblemGenerationParametersRequest(
    IReadOnlyList<GenerationParameterRequestItem> Parameters,
    string OutputValueType,
    [property: JsonRequired] int TargetCaseCount,
    [property: JsonRequired] int Seed
);