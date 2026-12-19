using StackDuel.Domain.TestCaseGeneration.Entities;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using StackDuel.Domain.TestSuites.Entities;
using StackDuel.Domain.TestSuites.Enums;

namespace StackDuel.Infrastructure.ExecutionEngine;

/// <summary>
/// Works out which structural value types a run needs built, and whether the language picked to
/// run it can build them. A language that cannot has to stop the run: its template would hand the
/// solution a plain array where a structure was meant, and the wrong answer would explain nothing.
/// </summary>
internal static class GenerationStructureSupport
{
    public static IReadOnlyCollection<string> UsedBy(
        IReadOnlyList<TestCase> testCases,
        IReadOnlyDictionary<Guid, TestCaseGenerationSpec> generationSpecs
    )
    {
        HashSet<string> structures = new(StringComparer.Ordinal);

        foreach (TestCase testCase in testCases)
        {
            IEnumerable<string> inputTypes =
                testCase.Source == TestCaseSource.Generated
                    ? generationSpecs[testCase.GenerationSpecId!.Value].Parameters.Select(p => p.ValueType)
                    : testCase.Inputs.Select(i => i.ValueType);

            IEnumerable<string> valueTypes = inputTypes.Concat(
                testCase.ExpectedOutputs.Select(expected => expected.ValueType)
            );

            foreach (string valueType in valueTypes.Where(GenerationTypeCatalog.RequiresMaterialization))
                structures.Add(valueType);
        }

        return structures;
    }

    public static IReadOnlyList<string> Unsupported(
        IEnumerable<string> valueTypes,
        IReadOnlySet<string> buildableValueTypes
    ) =>
        [
            .. valueTypes
                .Where(GenerationTypeCatalog.RequiresMaterialization)
                .Where(valueType => !buildableValueTypes.Contains(valueType))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

    public static string Message(string languageName, IEnumerable<string> structures) =>
        $"{languageName} cannot build the {string.Join(", ", structures.Order(StringComparer.Ordinal))} "
        + "inputs this problem generates. Solve it in a language that can, or change the parameter value type.";
}