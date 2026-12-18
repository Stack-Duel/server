using System.Globalization;
using System.Text.Json.Serialization;

namespace StackDuel.Domain.TestCaseGeneration.ValueObjects;

public static class GenerationConstraintKinds
{
    public const string Range = "range";
    public const string Length = "length";
    public const string Charset = "charset";
    public const string Distinct = "distinct";
    public const string Sorted = "sorted";
}

public enum GenerationStage
{
    Draw = 1,
    Shape = 2,
    Assert = 3,
}

public enum SortDirection
{
    Ascending = 1,
    Descending = 2,
}

[JsonConverter(typeof(GenerationConstraintJsonConverter))]
public abstract record GenerationConstraint
{
    public abstract string Kind { get; }

    public abstract GenerationStage Stage { get; }

    public abstract string? Describe(string parameterName);
}

public sealed record RangeConstraint(double? Min, double? Max) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Range;

    public override GenerationStage Stage => GenerationStage.Draw;

    public override string? Describe(string parameterName) =>
        (Min, Max) switch
        {
            ({ } min, { } max) => $"{FormatBound(min)} ≤ {parameterName} ≤ {FormatBound(max)}",
            ({ } min, null) => $"{parameterName} ≥ {FormatBound(min)}",
            (null, { } max) => $"{parameterName} ≤ {FormatBound(max)}",
            _ => null,
        };

    private const double LargestExactIntegerDouble = 9007199254740992;

    private static string FormatBound(double value) =>
        double.IsInteger(value) && Math.Abs(value) < LargestExactIntegerDouble
            ? ((long)value).ToString(CultureInfo.InvariantCulture)
            : value.ToString("G", CultureInfo.InvariantCulture);
}

public sealed record LengthConstraint(int? Min, int? Max) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Length;

    public override GenerationStage Stage => GenerationStage.Draw;

    public override string? Describe(string parameterName) =>
        (Min, Max) switch
        {
            ({ } min, { } max) => $"{min} ≤ {parameterName}.length ≤ {max}",
            ({ } min, null) => $"{parameterName}.length ≥ {min}",
            (null, { } max) => $"{parameterName}.length ≤ {max}",
            _ => null,
        };
}

public sealed record CharsetConstraint(string? Chars) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Charset;

    public override GenerationStage Stage => GenerationStage.Draw;

    public override string? Describe(string parameterName) =>
        string.IsNullOrEmpty(Chars) ? null : $"{parameterName} uses only {string.Join(", ", Chars.Distinct())}";
}

public sealed record DistinctConstraint : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Distinct;

    public override GenerationStage Stage => GenerationStage.Shape;

    public override string Describe(string parameterName) => $"{parameterName} contains no duplicates";
}

public sealed record SortedConstraint(SortDirection Direction = SortDirection.Ascending) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Sorted;

    public override GenerationStage Stage => GenerationStage.Shape;

    public override string Describe(string parameterName) =>
        Direction == SortDirection.Descending
            ? $"{parameterName} is sorted descending"
            : $"{parameterName} is sorted ascending";
}
/// <summary>
/// A constraint kind the platform does not recognise. Only ever produced when mapping an
/// author's request, so validation rejects it by name instead of the mapping throwing.
/// </summary>
public sealed record UnknownConstraint(string RequestedKind) : GenerationConstraint
{
    public override string Kind => RequestedKind;

    public override GenerationStage Stage => GenerationStage.Assert;

    public override string? Describe(string parameterName) => null;
}