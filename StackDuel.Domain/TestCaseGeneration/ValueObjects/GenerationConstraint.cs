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

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(RangeConstraint), GenerationConstraintKinds.Range)]
[JsonDerivedType(typeof(LengthConstraint), GenerationConstraintKinds.Length)]
[JsonDerivedType(typeof(CharsetConstraint), GenerationConstraintKinds.Charset)]
[JsonDerivedType(typeof(DistinctConstraint), GenerationConstraintKinds.Distinct)]
[JsonDerivedType(typeof(SortedConstraint), GenerationConstraintKinds.Sorted)]
public abstract record GenerationConstraint
{
    [JsonIgnore]
    public abstract string Kind { get; }

    [JsonIgnore]
    public abstract GenerationStage Stage { get; }
}

public sealed record RangeConstraint(double? Min, double? Max) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Range;

    public override GenerationStage Stage => GenerationStage.Draw;
}

public sealed record LengthConstraint(int? Min, int? Max) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Length;

    public override GenerationStage Stage => GenerationStage.Draw;
}

public sealed record CharsetConstraint(string? Chars) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Charset;

    public override GenerationStage Stage => GenerationStage.Draw;
}

public sealed record DistinctConstraint : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Distinct;

    public override GenerationStage Stage => GenerationStage.Shape;
}

public sealed record SortedConstraint(SortDirection Direction = SortDirection.Ascending) : GenerationConstraint
{
    public override string Kind => GenerationConstraintKinds.Sorted;

    public override GenerationStage Stage => GenerationStage.Shape;
}