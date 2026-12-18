using StackDuel.Application.TestCaseGeneration;
using StackDuel.Domain.TestCaseGeneration.Entities;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using StackDuel.Infrastructure.TestCaseGeneration;
using System.Text.Json;

namespace StackDuel.Infrastructure.Tests.TestCaseGeneration;

public class BogusTestCaseGeneratorServiceTests
{
    private const int Seed = 12345;

    private static TestCaseGenerationSpec SpecFor(params GenerationConstraint[] constraints) =>
        new(
            Guid.NewGuid(),
            [new GenerationParameterSpec("numbers", GenerationValueTypes.IntegerArray, constraints)],
            GenerationValueTypes.Integer,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );

    private static int[] GenerateArray(TestCaseGenerationSpec spec, int caseIndex = 0)
    {
        BogusTestCaseGeneratorService generator = new();
        IReadOnlyList<GeneratedValue> values = generator.GenerateInputs(spec, caseIndex);

        return JsonSerializer.Deserialize<int[]>(values.Single().Value) ?? [];
    }

    [Fact]
    public void GenerateInputs_DistinctConstraint_ProducesNoDuplicates()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(0, 1000),
            new LengthConstraint(20, 20),
            new DistinctConstraint()
        );

        int[] values = GenerateArray(spec);

        Assert.Equal(20, values.Length);
        Assert.Equal(values.Length, values.Distinct().Count());
    }

    [Fact]
    public void GenerateInputs_DistinctWithRangeNarrowerThanLength_ReturnsEveryAvailableValueOnce()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(1, 5),
            new LengthConstraint(20, 20),
            new DistinctConstraint()
        );

        int[] values = GenerateArray(spec);

        Assert.Equal(5, values.Length);
        Assert.Equal([1, 2, 3, 4, 5], [.. values.Order()]);
    }

    [Fact]
    public void GenerateInputs_SortedAscending_ReturnsValuesInOrder()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(-50, 50),
            new LengthConstraint(10, 10),
            new SortedConstraint()
        );

        int[] values = GenerateArray(spec);

        Assert.Equal([.. values.Order()], values);
    }

    [Fact]
    public void GenerateInputs_SortedDescending_ReturnsValuesInReverseOrder()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(-50, 50),
            new LengthConstraint(10, 10),
            new SortedConstraint(SortDirection.Descending)
        );

        int[] values = GenerateArray(spec);

        Assert.Equal([.. values.OrderDescending()], values);
    }

    [Fact]
    public void GenerateInputs_DistinctAndSorted_SatisfiesBoth()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(0, 200),
            new LengthConstraint(15, 15),
            new DistinctConstraint(),
            new SortedConstraint()
        );

        int[] values = GenerateArray(spec);

        Assert.Equal(15, values.Length);
        Assert.Equal(values.Length, values.Distinct().Count());
        Assert.Equal([.. values.Order()], values);
    }

    [Fact]
    public void GenerateInputs_SameSeedAndCaseIndex_IsReproducible()
    {
        TestCaseGenerationSpec spec = SpecFor(
            new RangeConstraint(0, 1000),
            new LengthConstraint(12, 12),
            new DistinctConstraint()
        );

        Assert.Equal(GenerateArray(spec, caseIndex: 7), GenerateArray(spec, caseIndex: 7));
    }

    [Fact]
    public void GenerateInputs_RangeConstraint_StaysWithinBounds()
    {
        TestCaseGenerationSpec spec = SpecFor(new RangeConstraint(10, 20), new LengthConstraint(30, 30));

        int[] values = GenerateArray(spec);

        Assert.All(values, value => Assert.InRange(value, 10, 20));
    }

    [Fact]
    public void ALinkedListDrawsTheSameValuesAnIntegerArrayWould()
    {
        GenerationConstraint[] constraints = [new RangeConstraint(0, 50), new LengthConstraint(4, 4)];
        TestCaseGenerationSpec asArray = new(
            Guid.NewGuid(),
            [new GenerationParameterSpec("numbers", GenerationValueTypes.IntegerArray, constraints)],
            GenerationValueTypes.Integer,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );
        TestCaseGenerationSpec asLinkedList = new(
            Guid.NewGuid(),
            [new GenerationParameterSpec("numbers", GenerationValueTypes.LinkedList, constraints)],
            GenerationValueTypes.Integer,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );

        Assert.Equal(GenerateArray(asArray), GenerateArray(asLinkedList));
    }

    [Fact]
    public void ALinkedListIsGeneratedAsAnArrayCarryingItsOwnValueType()
    {
        TestCaseGenerationSpec spec = new(
            Guid.NewGuid(),
            [
                new GenerationParameterSpec(
                    "numbers",
                    GenerationValueTypes.LinkedList,
                    [new RangeConstraint(1, 9), new LengthConstraint(3, 3), new SortedConstraint()]
                ),
            ],
            GenerationValueTypes.LinkedList,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );

        GeneratedValue value = new BogusTestCaseGeneratorService().GenerateInputs(spec, 0).Single();
        int[] values = JsonSerializer.Deserialize<int[]>(value.Value) ?? [];

        Assert.Equal(GenerationValueTypes.LinkedList, value.ValueType);
        Assert.Equal(3, values.Length);
        Assert.Equal(values.OrderBy(v => v), values);
    }

    [Fact]
    public void ABinarySearchTreeDrawsDistinctValuesWithoutBeingAsked()
    {
        TestCaseGenerationSpec spec = new(
            Guid.NewGuid(),
            [
                new GenerationParameterSpec(
                    "nodes",
                    GenerationValueTypes.BinarySearchTree,
                    [new RangeConstraint(1, 12), new LengthConstraint(10, 10)]
                ),
            ],
            GenerationValueTypes.BinarySearchTree,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );

        GeneratedValue value = new BogusTestCaseGeneratorService().GenerateInputs(spec, 0).Single();
        int[] values = JsonSerializer.Deserialize<int[]>(value.Value) ?? [];

        Assert.Equal(GenerationValueTypes.BinarySearchTree, value.ValueType);
        Assert.Equal(values.Length, values.Distinct().Count());
    }

    [Fact]
    public void AnIntegerArrayStillAllowsDuplicatesUnlessDistinctIsAsked()
    {
        TestCaseGenerationSpec spec = new(
            Guid.NewGuid(),
            [
                new GenerationParameterSpec(
                    "numbers",
                    GenerationValueTypes.IntegerArray,
                    [new RangeConstraint(1, 2), new LengthConstraint(12, 12)]
                ),
            ],
            GenerationValueTypes.Integer,
            targetCaseCount: 1,
            seed: Seed,
            version: 1
        );

        int[] values =
            JsonSerializer.Deserialize<int[]>(
                new BogusTestCaseGeneratorService().GenerateInputs(spec, 0).Single().Value
            ) ?? [];

        Assert.Equal(12, values.Length);
        Assert.True(values.Distinct().Count() < values.Length);
    }
}