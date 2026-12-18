using StackDuel.Application.Problems;
using StackDuel.Domain.Problems.ValueObjects;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Application.Tests.Problems;

public class ProblemConstraintDescriptionsTests
{
    private static ProblemGenerationSpec SpecFor(params GenerationParameterSpec[] parameters) =>
        new(parameters, GenerationValueTypes.Integer, TargetCaseCount: 20, Seed: 1);

    [Fact]
    public void For_NoSpec_ReturnsNothing()
    {
        Assert.Empty(ProblemConstraintDescriptions.For(null));
    }

    [Fact]
    public void For_DescribesEveryConstraintOfEveryParameterInOrder()
    {
        ProblemGenerationSpec spec = SpecFor(
            new GenerationParameterSpec(
                "nums",
                GenerationValueTypes.IntegerArray,
                [new RangeConstraint(-1000, 1000), new LengthConstraint(1, 500), new DistinctConstraint()]
            ),
            new GenerationParameterSpec("target", GenerationValueTypes.Integer, [new RangeConstraint(0, 2000)])
        );

        Assert.Equal(
            [
                "-1000 ≤ nums ≤ 1000",
                "1 ≤ nums.length ≤ 500",
                "nums contains no duplicates",
                "0 ≤ target ≤ 2000",
            ],
            ProblemConstraintDescriptions.For(spec)
        );
    }

    [Fact]
    public void For_SkipsConstraintsThatDescribeNothing()
    {
        ProblemGenerationSpec spec = SpecFor(
            new GenerationParameterSpec(
                "n",
                GenerationValueTypes.Integer,
                [new RangeConstraint(null, null), new RangeConstraint(5, 9)]
            )
        );

        Assert.Equal(["5 ≤ n ≤ 9"], ProblemConstraintDescriptions.For(spec));
    }

    [Fact]
    public void For_ParameterWithNoConstraints_ContributesNothing()
    {
        ProblemGenerationSpec spec = SpecFor(
            new GenerationParameterSpec("flag", GenerationValueTypes.Boolean, [])
        );

        Assert.Empty(ProblemConstraintDescriptions.For(spec));
    }
}