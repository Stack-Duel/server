using Bogus;
using StackDuel.Application.TestCaseGeneration;
using StackDuel.Domain.TestCaseGeneration.Entities;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using System.Text.Json;

namespace StackDuel.Infrastructure.TestCaseGeneration;

internal sealed class BogusTestCaseGeneratorService : ITestCaseGeneratorService
{
    private const string DefaultCharset = "abcdefghijklmnopqrstuvwxyz";
    private const int DefaultMin = -1000;
    private const int DefaultMax = 1000;
    private const int DefaultLengthMin = 1;
    private const int DefaultLengthMax = 10;
    private const int DistinctDrawAttemptsPerElement = 10;

    public IReadOnlyList<GeneratedValue> GenerateInputs(TestCaseGenerationSpec spec, int caseIndex)
    {
        var random = new Randomizer(unchecked((spec.Seed * 397) ^ caseIndex));

        return [.. spec.Parameters.Select(parameter => GenerateValue(parameter, random))];
    }

    private static GeneratedValue GenerateValue(GenerationParameterSpec parameter, Randomizer random)
    {
        return parameter.ValueType switch
        {
            GenerationValueTypes.Integer => new GeneratedValue(
                random.Int(IntegerMin(parameter), IntegerMax(parameter)).ToString(),
                parameter.ValueType
            ),

            GenerationValueTypes.Double => new GeneratedValue(
                random.Double(DoubleMin(parameter), DoubleMax(parameter)).ToString("R"),
                parameter.ValueType
            ),

            GenerationValueTypes.Boolean => new GeneratedValue(random.Bool() ? "true" : "false", parameter.ValueType),

            GenerationValueTypes.String => new GeneratedValue(
                JsonSerializer.Serialize(GenerateString(parameter, random)),
                parameter.ValueType
            ),

            GenerationValueTypes.IntegerArray
            or GenerationValueTypes.LinkedList
            or GenerationValueTypes.BinarySearchTree => new GeneratedValue(
                JsonSerializer.Serialize(ShapeIntArray(parameter, GenerateIntArray(parameter, random))),
                parameter.ValueType
            ),

            _ => throw new NotSupportedException($"Unsupported generation value type '{parameter.ValueType}'."),
        };
    }

    private static string GenerateString(GenerationParameterSpec parameter, Randomizer random)
    {
        LengthConstraint? length = parameter.Constraint<LengthConstraint>();
        int minLength = length?.Min ?? DefaultLengthMin;
        int maxLength = length?.Max ?? Math.Max(minLength, DefaultLengthMax);

        string charset = parameter.Constraint<CharsetConstraint>()?.Chars ?? DefaultCharset;

        return random.String2(minLength, maxLength, charset);
    }

    private static int[] GenerateIntArray(GenerationParameterSpec parameter, Randomizer random)
    {
        LengthConstraint? lengthConstraint = parameter.Constraint<LengthConstraint>();
        int minLength = lengthConstraint?.Min ?? DefaultLengthMin;
        int maxLength = lengthConstraint?.Max ?? Math.Max(minLength, DefaultLengthMax);
        int length = random.Int(minLength, maxLength);

        int min = IntegerMin(parameter);
        int max = IntegerMax(parameter);

        bool distinct =
            parameter.Has(GenerationConstraintKinds.Distinct)
            || GenerationTypeCatalog.Implies(parameter.ValueType, GenerationConstraintKinds.Distinct);

        return distinct ? DrawDistinct(length, min, max, random) : DrawAny(length, min, max, random);
    }

    private static int[] DrawAny(int length, int min, int max, Randomizer random)
    {
        int[] values = new int[length];
        for (int i = 0; i < length; i++)
            values[i] = random.Int(min, max);

        return values;
    }

    private static int[] DrawDistinct(int length, int min, int max, Randomizer random)
    {
        long available = (long)max - min + 1;
        int target = available < length ? (int)available : length;

        HashSet<int> seen = new(target);
        List<int> drawn = new(target);
        int attempts = target * DistinctDrawAttemptsPerElement;

        while (drawn.Count < target && attempts-- > 0)
        {
            int candidate = random.Int(min, max);
            if (seen.Add(candidate))
                drawn.Add(candidate);
        }

        for (int candidate = min; drawn.Count < target && candidate <= max; candidate++)
        {
            if (seen.Add(candidate))
                drawn.Add(candidate);
        }

        return [.. drawn];
    }

    private static int[] ShapeIntArray(GenerationParameterSpec parameter, int[] values)
    {
        SortedConstraint? sorted = parameter.Constraint<SortedConstraint>();

        if (sorted is null)
            return values;

        Array.Sort(values);

        if (sorted.Direction == SortDirection.Descending)
            Array.Reverse(values);

        return values;
    }

    private static int IntegerMin(GenerationParameterSpec parameter) =>
        (int)(parameter.Constraint<RangeConstraint>()?.Min ?? DefaultMin);

    private static int IntegerMax(GenerationParameterSpec parameter) =>
        (int)(parameter.Constraint<RangeConstraint>()?.Max ?? DefaultMax);

    private static double DoubleMin(GenerationParameterSpec parameter) =>
        parameter.Constraint<RangeConstraint>()?.Min ?? 0;

    private static double DoubleMax(GenerationParameterSpec parameter) =>
        parameter.Constraint<RangeConstraint>()?.Max ?? DefaultMax;
}