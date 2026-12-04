using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Domain.Tests.TestCaseGeneration;

public class GenerationConstraintDescriptionTests
{
    [Fact]
    public void Range_WithBothBounds_ReadsAsAnInequality()
    {
        Assert.Equal("1 ≤ n ≤ 100000", new RangeConstraint(1, 100000).Describe("n"));
    }

    [Fact]
    public void Range_WithOneBound_OnlyStatesThatBound()
    {
        Assert.Equal("n ≥ 0", new RangeConstraint(0, null).Describe("n"));
        Assert.Equal("n ≤ 50", new RangeConstraint(null, 50).Describe("n"));
    }

    [Fact]
    public void Range_WithNoBounds_DescribesNothing()
    {
        Assert.Null(new RangeConstraint(null, null).Describe("n"));
    }

    [Fact]
    public void Range_WithAFractionalBound_KeepsTheFraction()
    {
        Assert.Equal("0.5 ≤ x ≤ 2.25", new RangeConstraint(0.5, 2.25).Describe("x"));
    }

    [Fact]
    public void Range_WithAWholeNumberBound_DropsTheDecimalPoint()
    {
        Assert.Equal("1 ≤ n ≤ 10", new RangeConstraint(1.0, 10.0).Describe("n"));
    }

    [Fact]
    public void Length_DescribesTheParameterLength()
    {
        Assert.Equal("1 ≤ nums.length ≤ 500", new LengthConstraint(1, 500).Describe("nums"));
        Assert.Equal("nums.length ≥ 2", new LengthConstraint(2, null).Describe("nums"));
        Assert.Null(new LengthConstraint(null, null).Describe("nums"));
    }

    [Fact]
    public void Charset_ListsTheCharactersOnce()
    {
        Assert.Equal("text uses only a, b, c", new CharsetConstraint("abcc").Describe("text"));
        Assert.Null(new CharsetConstraint("").Describe("text"));
    }

    [Fact]
    public void Distinct_SaysThereAreNoDuplicates()
    {
        Assert.Equal("nums contains no duplicates", new DistinctConstraint().Describe("nums"));
    }

    [Fact]
    public void Sorted_NamesTheDirection()
    {
        Assert.Equal("nums is sorted ascending", new SortedConstraint().Describe("nums"));
        Assert.Equal(
            "nums is sorted descending",
            new SortedConstraint(SortDirection.Descending).Describe("nums")
        );
    }
}