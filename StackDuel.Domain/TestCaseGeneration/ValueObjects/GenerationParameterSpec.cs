using System.Text.Json.Serialization;

namespace StackDuel.Domain.TestCaseGeneration.ValueObjects;

/// <summary>
/// Declarative constraint for one generated input parameter — data, not code, so it is
/// safe to accept from an untrusted problem author. Interpreted by a generator service
/// (e.g. one backed by Bogus) rather than executed.
/// </summary>
[JsonConverter(typeof(GenerationParameterSpecJsonConverter))]
public sealed record GenerationParameterSpec
{
    [JsonConstructor]
    public GenerationParameterSpec(string Name, string ValueType, IReadOnlyList<GenerationConstraint> Constraints)
    {
        this.Name = !string.IsNullOrWhiteSpace(Name)
            ? Name
            : throw new ArgumentException("Name must not be empty.", nameof(Name));

        this.ValueType = !string.IsNullOrWhiteSpace(ValueType)
            ? ValueType
            : throw new ArgumentException("Value type must not be empty.", nameof(ValueType));

        this.Constraints = Constraints ?? [];
    }

    public GenerationParameterSpec(
        string Name,
        string ValueType,
        double? Min,
        double? Max,
        int? LengthMin,
        int? LengthMax,
        string? Charset
    )
        : this(Name, ValueType, BuildConstraints(Min, Max, LengthMin, LengthMax, Charset)) { }

    public string Name { get; }

    public string ValueType { get; }

    public IReadOnlyList<GenerationConstraint> Constraints { get; }

    public T? Constraint<T>()
        where T : GenerationConstraint => Constraints.OfType<T>().FirstOrDefault();

    public bool Has(string constraintKind) =>
        Constraints.Any(constraint => constraint.Kind == constraintKind);

    private static IReadOnlyList<GenerationConstraint> BuildConstraints(
        double? min,
        double? max,
        int? lengthMin,
        int? lengthMax,
        string? charset
    )
    {
        List<GenerationConstraint> constraints = [];

        if (min.HasValue || max.HasValue)
            constraints.Add(new RangeConstraint(min, max));

        if (lengthMin.HasValue || lengthMax.HasValue)
            constraints.Add(new LengthConstraint(lengthMin, lengthMax));

        if (charset is not null)
            constraints.Add(new CharsetConstraint(charset));

        return constraints;
    }
}