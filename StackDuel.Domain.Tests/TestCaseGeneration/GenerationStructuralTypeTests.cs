using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Domain.Tests.TestCaseGeneration;

public class GenerationStructuralTypeTests
{
    [Theory]
    [InlineData(GenerationValueTypes.LinkedList)]
    [InlineData(GenerationValueTypes.BinarySearchTree)]
    public void AStructuralTypeIsSupportedAndNeedsBuilding(string valueType)
    {
        Assert.True(GenerationValueTypes.IsSupported(valueType));
        Assert.True(GenerationTypeCatalog.RequiresMaterialization(valueType));
    }

    [Theory]
    [InlineData(GenerationValueTypes.Integer)]
    [InlineData(GenerationValueTypes.IntegerArray)]
    [InlineData(GenerationValueTypes.String)]
    public void APlainTypeNeedsNoBuilding(string valueType)
    {
        Assert.False(GenerationTypeCatalog.RequiresMaterialization(valueType));
    }

    [Fact]
    public void AnUnknownTypeNeedsNoBuildingAndImpliesNothing()
    {
        Assert.False(GenerationTypeCatalog.RequiresMaterialization("matrix"));
        Assert.False(GenerationTypeCatalog.Implies("matrix", GenerationConstraintKinds.Distinct));
        Assert.Null(GenerationTypeCatalog.Find("matrix"));
    }

    [Fact]
    public void ASearchTreeImpliesDistinctButDoesNotAllowItToBeAskedForTwice()
    {
        Assert.True(
            GenerationTypeCatalog.Implies(GenerationValueTypes.BinarySearchTree, GenerationConstraintKinds.Distinct)
        );
        Assert.False(
            GenerationTypeCatalog.Allows(GenerationValueTypes.BinarySearchTree, GenerationConstraintKinds.Sorted)
        );
    }

    [Fact]
    public void ALinkedListTakesTheSameConstraintsAnIntegerArrayDoes()
    {
        foreach (
            string kind in (string[])
                [
                    GenerationConstraintKinds.Range,
                    GenerationConstraintKinds.Length,
                    GenerationConstraintKinds.Distinct,
                    GenerationConstraintKinds.Sorted,
                ]
        )
            Assert.True(GenerationTypeCatalog.Allows(GenerationValueTypes.LinkedList, kind));
    }

    [Fact]
    public void AnUnknownConstraintKeepsTheKindItWasAskedForAndDescribesNothing()
    {
        UnknownConstraint constraint = new("teleport");

        Assert.Equal("teleport", constraint.Kind);
        Assert.Equal(GenerationStage.Assert, constraint.Stage);
        Assert.Null(constraint.Describe("nums"));
    }
}