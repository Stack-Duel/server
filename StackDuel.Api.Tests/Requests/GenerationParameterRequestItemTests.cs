using StackDuel.Api.Requests.Problem;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Api.Tests.Requests;

public class GenerationParameterRequestItemTests
{
    private static GenerationConstraint Map(
        string kind,
        double? min = null,
        double? max = null,
        string? chars = null,
        string? direction = null
    ) => new GenerationConstraintRequestItem(kind, min, max, chars, direction).ToConstraint();

    [Fact]
    public void ARangeRequestCarriesItsBounds()
    {
        RangeConstraint range = Assert.IsType<RangeConstraint>(Map("range", min: -5, max: 5));

        Assert.Equal(-5, range.Min);
        Assert.Equal(5, range.Max);
    }

    [Fact]
    public void ALengthRequestNarrowsItsBoundsToIntegers()
    {
        LengthConstraint length = Assert.IsType<LengthConstraint>(Map("length", min: 1, max: 20));

        Assert.Equal(1, length.Min);
        Assert.Equal(20, length.Max);
    }

    [Fact]
    public void ALengthBoundBeyondIntegerRangeIsDropped()
    {
        LengthConstraint length = Assert.IsType<LengthConstraint>(Map("length", min: 1, max: 1e18));

        Assert.Equal(1, length.Min);
        Assert.Null(length.Max);
    }

    [Theory]
    [InlineData("descending", SortDirection.Descending)]
    [InlineData("DESCENDING", SortDirection.Descending)]
    [InlineData("ascending", SortDirection.Ascending)]
    [InlineData(null, SortDirection.Ascending)]
    public void ASortedRequestReadsItsDirection(string? direction, SortDirection expected)
    {
        SortedConstraint sorted = Assert.IsType<SortedConstraint>(Map("sorted", direction: direction));

        Assert.Equal(expected, sorted.Direction);
    }

    [Fact]
    public void ACharsetRequestCarriesItsCharacters()
    {
        Assert.Equal("abc", Assert.IsType<CharsetConstraint>(Map("charset", chars: "abc")).Chars);
    }

    [Fact]
    public void ADistinctRequestNeedsNothingElse()
    {
        Assert.IsType<DistinctConstraint>(Map("distinct"));
    }

    [Fact]
    public void AnUnrecognisedKindSurvivesMappingSoValidationCanNameIt()
    {
        UnknownConstraint unknown = Assert.IsType<UnknownConstraint>(Map("teleport"));

        Assert.Equal("teleport", unknown.Kind);
        Assert.False(GenerationTypeCatalog.Allows(GenerationValueTypes.IntegerArray, unknown.Kind));
    }

    [Fact]
    public void AParameterWithoutConstraintsBecomesASpecWithNone()
    {
        GenerationParameterSpec spec = new GenerationParameterRequestItem(
            "flag",
            GenerationValueTypes.Boolean,
            null
        ).ToSpec();

        Assert.Equal("flag", spec.Name);
        Assert.Empty(spec.Constraints);
    }
}