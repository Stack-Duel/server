using StackDuel.Application.ExecutionEngine;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using StackDuel.Infrastructure.ExecutionEngine.CodeTemplates;

namespace StackDuel.Infrastructure.Tests.ExecutionEngine.CodeTemplates;

public class JavaScriptStructureTemplateTests
{
    private static CodeTemplateContext Context(string outputValueType, params string[] inputValueTypes) =>
        new(
            UserCode: "function solve() {}",
            FunctionName: "solve",
            Inputs: [.. inputValueTypes.Select(valueType => new CodeTemplateInput("[1,2,3]", valueType))],
            AdditionalFiles: null,
            OutputValueType: outputValueType
        );

    public static TheoryData<ICodeTemplateStrategy> Strategies =>
        [new JavaScriptCodeTemplateStrategy(), new TypeScriptCodeTemplateStrategy()];

    [Theory]
    [MemberData(nameof(Strategies))]
    public void TheStructurePreludeTravelsWithTheProgram(ICodeTemplateStrategy strategy)
    {
        string rendered = strategy.Render(Context(GenerationValueTypes.Integer, GenerationValueTypes.LinkedList));

        Assert.Contains("const __structures = {", rendered, StringComparison.Ordinal);
        Assert.Contains("linked_list: {", rendered, StringComparison.Ordinal);
        Assert.Contains("binary_search_tree: {", rendered, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void EveryArgumentCarriesItsValueTypeInOrder(ICodeTemplateStrategy strategy)
    {
        string rendered = strategy.Render(
            Context(
                GenerationValueTypes.LinkedList,
                GenerationValueTypes.LinkedList,
                GenerationValueTypes.Integer,
                GenerationValueTypes.BinarySearchTree
            )
        );

        Assert.Contains("[\"linked_list\",\"integer\",\"binary_search_tree\"]", rendered, StringComparison.Ordinal);
        Assert.Contains("\"linked_list\"", rendered, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void AProblemWithNoStructuresStillRendersAUsableProgram(ICodeTemplateStrategy strategy)
    {
        string rendered = strategy.Render(Context(GenerationValueTypes.Integer, GenerationValueTypes.Integer));

        Assert.Contains("[\"integer\"]", rendered, StringComparison.Ordinal);
        Assert.Contains("solve", rendered, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void TheStrategyDeclaresEveryStructureTheCatalogKnows(ICodeTemplateStrategy strategy)
    {
        string[] unbuildable =
        [
            .. GenerationTypeCatalog
                .All.Where(descriptor => descriptor.RequiresMaterialization)
                .Select(descriptor => descriptor.Name)
                .Where(name => !strategy.MaterializedValueTypes.Contains(name)),
        ];

        Assert.Empty(unbuildable);
    }
}