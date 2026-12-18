using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using System.Text.Json;

namespace StackDuel.Domain.Tests.TestCaseGeneration;

public class GenerationParameterSpecSerializationTests
{
    [Fact]
    public void Deserialize_FlatShapeWithoutConstraints_IsRejected()
    {
        const string flat = """
            {"Name":"numbers","ValueType":"integer_array","Min":-5,"Max":5,"LengthMin":1,"LengthMax":20,"Charset":null}
            """;

        JsonException exception = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<GenerationParameterSpec>(flat)
        );

        Assert.Contains("numbers", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_EmptyConstraintList_IsAParameterWithNoConstraints()
    {
        const string json = """
            {"Name":"flag","ValueType":"boolean","Constraints":[]}
            """;

        GenerationParameterSpec? parameter = JsonSerializer.Deserialize<GenerationParameterSpec>(json);

        Assert.NotNull(parameter);
        Assert.Empty(parameter.Constraints);
    }

    [Fact]
    public void RoundTrip_NewShape_PreservesEveryConstraint()
    {
        GenerationParameterSpec original = new(
            "numbers",
            GenerationValueTypes.IntegerArray,
            [
                new RangeConstraint(0, 50),
                new LengthConstraint(3, 8),
                new DistinctConstraint(),
                new SortedConstraint(SortDirection.Descending),
            ]
        );

        string json = JsonSerializer.Serialize(original);
        GenerationParameterSpec? restored = JsonSerializer.Deserialize<GenerationParameterSpec>(json);

        Assert.NotNull(restored);
        Assert.Equal(4, restored.Constraints.Count);
        Assert.Equal(0, restored.Constraint<RangeConstraint>()?.Min);
        Assert.Equal(50, restored.Constraint<RangeConstraint>()?.Max);
        Assert.Equal(3, restored.Constraint<LengthConstraint>()?.Min);
        Assert.True(restored.Has(GenerationConstraintKinds.Distinct));
        Assert.Equal(SortDirection.Descending, restored.Constraint<SortedConstraint>()?.Direction);
    }

    [Fact]
    public void LegacyConstructor_WithNoBounds_ProducesNoConstraints()
    {
        GenerationParameterSpec parameter = new("flag", GenerationValueTypes.Boolean, null, null, null, null, null);

        Assert.Empty(parameter.Constraints);
    }

    [Fact]
    public void Serialize_WritesAnExplicitKindDiscriminatorPerConstraint()
    {
        GenerationParameterSpec parameter = new(
            "numbers",
            GenerationValueTypes.IntegerArray,
            [new RangeConstraint(0, 9), new DistinctConstraint()]
        );

        string json = JsonSerializer.Serialize(parameter);

        Assert.Contains("\"Kind\":\"range\"", json);
        Assert.Contains("\"Kind\":\"distinct\"", json);
        Assert.DoesNotContain("$kind", json);
        Assert.DoesNotContain("Stage", json);
    }

    [Fact]
    public void Deserialize_SortedDirection_RoundTripsAsAReadableString()
    {
        GenerationParameterSpec parameter = new(
            "numbers",
            GenerationValueTypes.IntegerArray,
            [new SortedConstraint(SortDirection.Descending)]
        );

        string json = JsonSerializer.Serialize(parameter);

        Assert.Contains("\"Direction\":\"descending\"", json);

        GenerationParameterSpec? restored = JsonSerializer.Deserialize<GenerationParameterSpec>(json);

        Assert.Equal(SortDirection.Descending, restored?.Constraint<SortedConstraint>()?.Direction);
    }

    [Fact]
    public void Deserialize_UnknownConstraintKind_Throws()
    {
        const string json = """
            {"Name":"numbers","ValueType":"integer_array","Constraints":[{"Kind":"palindromic"}]}
            """;

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationParameterSpec>(json));
    }

    [Fact]
    public void Deserialize_ConstraintWithoutAKind_Throws()
    {
        const string json = """
            {"Name":"numbers","ValueType":"integer_array","Constraints":[{"Min":1,"Max":5}]}
            """;

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationParameterSpec>(json));
    }
}