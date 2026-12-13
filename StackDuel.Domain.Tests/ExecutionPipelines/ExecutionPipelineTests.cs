using StackDuel.Domain.ExecutionPipelines;
using StackDuel.Domain.ExecutionPipelines.Entities;
using StackDuel.Domain.ExecutionPipelines.Enums;

namespace StackDuel.Domain.Tests.ExecutionPipelines;

public class ExecutionPipelineTests
{
    private static ExecutionPipeline NewPipeline() => new("Judge0");

    private static ExecutionPipelineStep AddStep(ExecutionPipeline pipeline, int stepOrder, string name = "step") =>
        pipeline.AddStep(ExecutionPipelineStepType.Judge0Poll, stepOrder, 3, 30, isPolling: false, name);

    [Fact]
    public void Constructor_SetsNameAndDescription()
    {
        var pipeline = new ExecutionPipeline("Judge0", "Runs code remotely.");

        Assert.Equal("Judge0", pipeline.Name);
        Assert.Equal("Runs code remotely.", pipeline.Description);
    }

    [Fact]
    public void Constructor_DescriptionIsOptional()
    {
        Assert.Null(new ExecutionPipeline("Judge0").Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => new ExecutionPipeline(name));
    }

    [Fact]
    public void AddStep_AppendsToSteps()
    {
        ExecutionPipeline pipeline = NewPipeline();

        ExecutionPipelineStep step = AddStep(pipeline, 1, "submit");

        Assert.Same(step, Assert.Single(pipeline.Steps));
        Assert.Equal("submit", step.Name);
    }

    [Fact]
    public void FirstStep_NoSteps_IsNull()
    {
        Assert.Null(NewPipeline().FirstStep());
    }

    [Fact]
    public void FirstStep_ReturnsTheLowestOrderRegardlessOfInsertionOrder()
    {
        ExecutionPipeline pipeline = NewPipeline();
        AddStep(pipeline, 3, "third");
        AddStep(pipeline, 1, "first");
        AddStep(pipeline, 2, "second");

        Assert.Equal("first", pipeline.FirstStep()!.Name);
    }

    [Fact]
    public void NextStep_ReturnsTheNextHigherOrder()
    {
        ExecutionPipeline pipeline = NewPipeline();
        AddStep(pipeline, 1, "first");
        AddStep(pipeline, 2, "second");
        AddStep(pipeline, 3, "third");

        Assert.Equal("second", pipeline.NextStep(1)!.Name);
    }

    [Fact]
    public void NextStep_SkipsGapsInTheOrdering()
    {
        ExecutionPipeline pipeline = NewPipeline();
        AddStep(pipeline, 1, "first");
        AddStep(pipeline, 10, "tenth");

        Assert.Equal("tenth", pipeline.NextStep(1)!.Name);
    }

    [Fact]
    public void NextStep_PastTheLastStep_IsNull()
    {
        ExecutionPipeline pipeline = NewPipeline();
        AddStep(pipeline, 1, "first");

        Assert.Null(pipeline.NextStep(1));
    }

    [Fact]
    public void NextStep_NoSteps_IsNull()
    {
        Assert.Null(NewPipeline().NextStep(0));
    }
}

public class ExecutionPipelineStepTests
{
    private static ExecutionPipelineStep Step(int maxAttempts = 3, int timeoutSeconds = 30, string name = "submit") =>
        new ExecutionPipeline("Judge0").AddStep(
            ExecutionPipelineStepType.Judge0Poll,
            1,
            maxAttempts,
            timeoutSeconds,
            isPolling: true,
            name
        );

    [Fact]
    public void Constructor_SetsEveryField()
    {
        ExecutionPipelineStep step = Step();

        Assert.Equal(ExecutionPipelineStepType.Judge0Poll, step.StepType);
        Assert.Equal(1, step.StepOrder);
        Assert.Equal(3, step.MaxAttempts);
        Assert.Equal(30, step.TimeoutSeconds);
        Assert.True(step.IsPolling);
        Assert.Equal("submit", step.Name);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveMaxAttempts_Throws(int maxAttempts)
    {
        Assert.Throws<ArgumentException>(() => Step(maxAttempts: maxAttempts));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveTimeout_Throws(int timeoutSeconds)
    {
        Assert.Throws<ArgumentException>(() => Step(timeoutSeconds: timeoutSeconds));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => Step(name: name));
    }
}