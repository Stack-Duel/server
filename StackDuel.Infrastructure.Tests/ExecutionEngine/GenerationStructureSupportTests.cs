using StackDuel.Domain.TestCaseGeneration.Entities;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using StackDuel.Domain.TestSuites.Entities;
using StackDuel.Domain.TestSuites.Enums;
using StackDuel.Infrastructure.ExecutionEngine;

namespace StackDuel.Infrastructure.Tests.ExecutionEngine;

public class GenerationStructureSupportTests
{
    private static readonly IReadOnlySet<string> BuildsBoth = new HashSet<string>(StringComparer.Ordinal)
    {
        GenerationValueTypes.LinkedList,
        GenerationValueTypes.BinarySearchTree,
    };

    private static readonly IReadOnlySet<string> BuildsNothing = new HashSet<string>(StringComparer.Ordinal);

    private static TestSuite Suite() => new("suite", TestSuiteType.Hidden);

    private static TestCaseGenerationSpec SpecWith(params string[] valueTypes) =>
        new(
            Guid.NewGuid(),
            [.. valueTypes.Select(valueType => new GenerationParameterSpec("p", valueType, []))],
            GenerationValueTypes.Integer,
            targetCaseCount: 1,
            seed: 1,
            version: 1
        );

    [Fact]
    public void AnAuthoredCaseReportsTheStructuresItsInputsUse()
    {
        TestSuite suite = Suite();
        TestCase testCase = suite.AddTestCase("case");
        testCase.AddInput("[1,2]", GenerationValueTypes.LinkedList);
        testCase.AddInput("3", GenerationValueTypes.Integer);
        testCase.AddExpectedOutput("[2,1]", GenerationValueTypes.IntegerArray);

        IReadOnlyCollection<string> structures = GenerationStructureSupport.UsedBy([testCase], new Dictionary<Guid, TestCaseGenerationSpec>());

        Assert.Equal([GenerationValueTypes.LinkedList], structures);
    }

    [Fact]
    public void AnAuthoredCaseReportsAStructureUsedOnlyByItsExpectedOutput()
    {
        TestSuite suite = Suite();
        TestCase testCase = suite.AddTestCase("case");
        testCase.AddInput("3", GenerationValueTypes.Integer);
        testCase.AddExpectedOutput("[1,2]", GenerationValueTypes.BinarySearchTree);

        IReadOnlyCollection<string> structures = GenerationStructureSupport.UsedBy([testCase], new Dictionary<Guid, TestCaseGenerationSpec>());

        Assert.Equal([GenerationValueTypes.BinarySearchTree], structures);
    }

    [Fact]
    public void AGeneratedCaseReadsItsStructuresFromTheSpecRatherThanItsOwnInputs()
    {
        TestCaseGenerationSpec spec = SpecWith(GenerationValueTypes.LinkedList, GenerationValueTypes.Integer);
        TestSuite suite = Suite();
        TestCase testCase = suite.AddGeneratedTestCase("case", spec.Id, 0);
        testCase.AddExpectedOutput("[1]", GenerationValueTypes.IntegerArray);

        IReadOnlyCollection<string> structures = GenerationStructureSupport.UsedBy(
            [testCase],
            new Dictionary<Guid, TestCaseGenerationSpec> { [spec.Id] = spec }
        );

        Assert.Equal([GenerationValueTypes.LinkedList], structures);
    }

    [Fact]
    public void ACaseUsingNoStructuresReportsNone()
    {
        TestSuite suite = Suite();
        TestCase testCase = suite.AddTestCase("case");
        testCase.AddInput("[1,2]", GenerationValueTypes.IntegerArray);
        testCase.AddExpectedOutput("3", GenerationValueTypes.Integer);

        Assert.Empty(GenerationStructureSupport.UsedBy([testCase], new Dictionary<Guid, TestCaseGenerationSpec>()));
    }

    [Fact]
    public void TheSameStructureAcrossSeveralCasesIsReportedOnce()
    {
        TestSuite suite = Suite();
        TestCase first = suite.AddTestCase("first");
        first.AddInput("[1]", GenerationValueTypes.LinkedList);
        first.AddExpectedOutput("1", GenerationValueTypes.Integer);
        TestCase second = suite.AddTestCase("second");
        second.AddInput("[2]", GenerationValueTypes.LinkedList);
        second.AddExpectedOutput("2", GenerationValueTypes.Integer);

        Assert.Single(
            GenerationStructureSupport.UsedBy([first, second], new Dictionary<Guid, TestCaseGenerationSpec>())
        );
    }

    [Fact]
    public void ALanguageThatBuildsNothingLeavesEveryStructureUnsupported()
    {
        IReadOnlyList<string> unsupported = GenerationStructureSupport.Unsupported(
            [GenerationValueTypes.LinkedList, GenerationValueTypes.BinarySearchTree],
            BuildsNothing
        );

        Assert.Equal([GenerationValueTypes.BinarySearchTree, GenerationValueTypes.LinkedList], unsupported);
    }

    [Fact]
    public void ALanguageThatBuildsThemAllLeavesNothingUnsupported()
    {
        Assert.Empty(
            GenerationStructureSupport.Unsupported(
                [GenerationValueTypes.LinkedList, GenerationValueTypes.BinarySearchTree],
                BuildsBoth
            )
        );
    }

    [Fact]
    public void AValueTypeNeedingNoBuildingIsNeverUnsupported()
    {
        Assert.Empty(
            GenerationStructureSupport.Unsupported(
                [GenerationValueTypes.IntegerArray, GenerationValueTypes.Integer, GenerationValueTypes.String],
                BuildsNothing
            )
        );
    }

    [Fact]
    public void ARepeatedUnsupportedStructureIsReportedOnce()
    {
        IReadOnlyList<string> unsupported = GenerationStructureSupport.Unsupported(
            [GenerationValueTypes.LinkedList, GenerationValueTypes.LinkedList],
            BuildsNothing
        );

        Assert.Equal([GenerationValueTypes.LinkedList], unsupported);
    }

    [Fact]
    public void TheMessageNamesTheLanguageAndEveryStructureInOrder()
    {
        string message = GenerationStructureSupport.Message(
            "Python",
            [GenerationValueTypes.LinkedList, GenerationValueTypes.BinarySearchTree]
        );

        Assert.Contains("Python", message, StringComparison.Ordinal);
        Assert.Contains("binary_search_tree, linked_list", message, StringComparison.Ordinal);
    }
}