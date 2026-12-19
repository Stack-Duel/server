using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Api.Requests.Problem;
using StackDuel.Application;
using StackDuel.Application.Commands.Problems.AddProblemSetup;
using StackDuel.Application.Commands.Problems.CancelProblemValidation;
using StackDuel.Application.Commands.Problems.CreateDraftProblem;
using StackDuel.Application.Commands.Problems.DeleteProblem;
using StackDuel.Application.Commands.Problems.RemoveProblemSetup;
using StackDuel.Application.Commands.Problems.SetProblemGenerationParameters;
using StackDuel.Application.Commands.Problems.SetProblemSampleTestCases;
using StackDuel.Application.Commands.Problems.SubmitProblemForValidation;
using StackDuel.Application.Commands.Problems.UpdateProblem;
using StackDuel.Application.Commands.Problems.UpsertProblemSetupReferenceSolution;
using StackDuel.Application.Problems.Dtos;
using StackDuel.Application.Queries.StudioProblems.GetInitialStudioProblemSetups;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemById;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemDeletionImpact;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemSetups;
using StackDuel.Application.StudioProblems.Dtos;
using StackDuel.Application.Tracks.Dtos;
using StackDuel.Domain.Problems.Enums;

namespace StackDuel.Api.Tests.Controllers;

public class StudioProblemControllerTests
{
    private readonly Mock<IMediator> _mediator = new();

    private StudioProblemController ControllerFor(UserContext userContext) =>
        ControllerAssert.WithHttpContext(new StudioProblemController(_mediator.Object, userContext));

    private static StudioProblemDetailsDto DetailsFor(Guid problemId) =>
        new(
            problemId,
            "two-sum",
            "Two Sum",
            DifficultyValue: 2,
            ProblemStatus.Published,
            TimeLimitMs: 2000,
            MemoryLimitMb: 256,
            SetupCount: 1,
            CreatedAt: DateTime.UtcNow,
            Question: "Given an array of integers, return two indices."
        );

    private static StudioProblemDetailsSetupDto SetupDto() =>
        new(
            Guid.NewGuid(),
            "3.12",
            Guid.NewGuid(),
            "Python",
            "def solve():",
            "solve",
            "def solve(): return 1",
            "1",
            "3"
        );

    private static CreateDraftProblemRequest DraftRequest(Guid trackId) =>
        new(
            "Two Sum",
            "Given an array of integers, return two indices.",
            ["arrays", "hash-map"],
            Difficulty: 2,
            TimeLimitMs: 2000,
            MemoryLimitMb: 256,
            trackId
        );

    [Fact]
    public async Task GetByIdAsync_ReturnsTheServicesProblem()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        StudioProblemDetailsDto details = DetailsFor(problemId);
        _mediator
            .Setup(x => x.Send(It.Is<GetStudioProblemByIdQuery>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StudioProblemDetailsDto>.Success(details));

        ActionResult<StudioProblemDetailsDto> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext(userId)
        ).GetByIdAsync(problemId, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(details, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetByIdAsync_PassesTheAuthenticatedUserIdAndToken()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        _mediator
            .Setup(x => x.Send(It.IsAny<GetStudioProblemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StudioProblemDetailsDto>.Success(DetailsFor(problemId)));

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).GetByIdAsync(problemId, cts.Token);

        _mediator.Verify(x => x.Send(It.Is<GetStudioProblemByIdQuery>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), cts.Token), Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_ServiceNotFound_IsSurfacedAsAnErrorStatus()
    {
        _mediator
            .Setup(x => x.Send(It.IsAny<GetStudioProblemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StudioProblemDetailsDto>.NotFound());

        ActionResult<StudioProblemDetailsDto> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext()
        ).GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task GetInitialStudioProblemAsync_ReturnsTheServicesSetup()
    {
        var setup = new InitialStudioProblemSetupDto([new TrackDto(Guid.NewGuid(), "sql", "SQL", true, [])]);
        _mediator
            .Setup(x => x.Send(It.IsAny<GetInitialStudioProblemSetupsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<InitialStudioProblemSetupDto>.Success(setup));

        ActionResult<InitialStudioProblemSetupDto> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext()
        ).GetInitialStudioProblemAsync(CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(setup, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetInitialStudioProblemAsync_PassesTheCancellationTokenThrough()
    {
        using CancellationTokenSource cts = new();
        _mediator
            .Setup(x => x.Send(It.IsAny<GetInitialStudioProblemSetupsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<InitialStudioProblemSetupDto>.Success(new InitialStudioProblemSetupDto([])));

        await ControllerFor(ControllerAssert.AuthenticatedContext()).GetInitialStudioProblemAsync(cts.Token);

        _mediator.Verify(x => x.Send(It.IsAny<GetInitialStudioProblemSetupsQuery>(), cts.Token), Times.Once);
    }

    [Fact]
    public async Task GetSetupsAsync_ReturnsTheServicesSetups()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        IEnumerable<StudioProblemDetailsSetupDto> setups = [SetupDto()];
        _mediator
            .Setup(x => x.Send(It.Is<GetStudioProblemSetupsQuery>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IEnumerable<StudioProblemDetailsSetupDto>>.Success(setups));

        ActionResult<IEnumerable<StudioProblemDetailsSetupDto>> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext(userId)
        ).GetSetupsAsync(problemId, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(setups, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetSetupsAsync_PassesTheAuthenticatedUserIdAndToken()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<GetStudioProblemSetupsQuery>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result<IEnumerable<StudioProblemDetailsSetupDto>>.Success([]));

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).GetSetupsAsync(problemId, cts.Token);

        _mediator.Verify(x => x.Send(It.Is<GetStudioProblemSetupsQuery>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), cts.Token), Times.Once);
    }

    [Fact]
    public async Task GetSetupsAsync_ServiceNotFound_IsSurfacedAsAnErrorStatus()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<GetStudioProblemSetupsQuery>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result<IEnumerable<StudioProblemDetailsSetupDto>>.NotFound());

        ActionResult<IEnumerable<StudioProblemDetailsSetupDto>> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext()
        ).GetSetupsAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task CreateAsync_ReturnsTheCreatedProblemId()
    {
        Guid createdId = Guid.NewGuid();
        _mediator
            .Setup(x => x.Send(It.IsAny<CreateDraftProblemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(createdId));

        ActionResult<Guid> result = await ControllerFor(ControllerAssert.AuthenticatedContext()).CreateAsync(
            DraftRequest(Guid.NewGuid()),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(createdId, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task CreateAsync_MapsEveryRequestFieldOntoTheInput()
    {
        using CancellationTokenSource cts = new();
        Guid trackId = Guid.NewGuid();
        CreateDraftProblemRequest request = DraftRequest(trackId);
        _mediator
            .Setup(x => x.Send(It.IsAny<CreateDraftProblemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(Guid.NewGuid()));

        await ControllerFor(ControllerAssert.AuthenticatedContext()).CreateAsync(request, cts.Token);

        _mediator.Verify(
            x =>
                x.Send(It.Is<CreateDraftProblemCommand>(c => c.Input.Title == request.Title && c.Input.Question == request.Question && c.Input.Tags.SequenceEqual(request.Tags) && c.Input.Difficulty == request.Difficulty && c.Input.TimeLimitMs == request.TimeLimitMs && c.Input.MemoryLimitMb == request.MemoryLimitMb && c.Input.TrackId == trackId), cts.Token),
            Times.Once
        );
    }

    [Fact]
    public async Task CreateAsync_ServiceInvalid_IsSurfacedAsAnErrorStatus()
    {
        _mediator
            .Setup(x => x.Send(It.IsAny<CreateDraftProblemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Invalid(new ValidationError { Identifier = "Title", ErrorMessage = "Required" }));

        ActionResult<Guid> result = await ControllerFor(ControllerAssert.AuthenticatedContext()).CreateAsync(
            DraftRequest(Guid.NewGuid()),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
    }

    private static UpdateStudioProblemMetadataRequest MetadataRequest() =>
        new(
            "Two Sum",
            new string('q', 60),
            Difficulty: 800,
            TimeLimitMs: 2000,
            MemoryLimitMb: 256,
            Tags: ["arrays"]
        );

    [Fact]
    public async Task UpdateMetadataAsync_PassesTheRouteIdAuthenticatedUserIdAndToken()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        UpdateStudioProblemMetadataRequest request = MetadataRequest();
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<UpdateProblemCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Success());

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).UpdateMetadataAsync(
            problemId,
            request,
            cts.Token
        );

        _mediator.Verify(
            x =>
                x.Send(It.Is<UpdateProblemCommand>(c => c.ProblemId == problemId && c.Title == request.Title && c.Question == request.Question && c.Difficulty == request.Difficulty && c.TimeLimitMs == request.TimeLimitMs && c.MemoryLimitMb == request.MemoryLimitMb && c.RequestedByUserId == userId), cts.Token),
            Times.Once
        );
    }

    [Fact]
    public async Task UpdateMetadataAsync_ServiceNotFound_IsSurfacedAsAnErrorStatus()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<UpdateProblemCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.NotFound());

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext()).UpdateMetadataAsync(
            Guid.NewGuid(),
            MetadataRequest(),
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task AddSetupAsync_PassesTheRouteIdAuthenticatedUserIdAndToken()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid languageVersionId = Guid.NewGuid();
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<AddProblemSetupCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result<Guid>.Success(Guid.NewGuid()));

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).AddSetupAsync(
            problemId,
            new AddProblemSetupRequest(languageVersionId),
            cts.Token
        );

        _mediator.Verify(
            x => x.Send(It.Is<AddProblemSetupCommand>(c => c.ProblemId == problemId && c.LanguageVersionId == languageVersionId && c.RequestedByUserId == userId), cts.Token),
            Times.Once
        );
    }

    [Fact]
    public async Task UpsertSetupSolutionAsync_PassesTheRouteIdAuthenticatedUserIdAndToken()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        var request = new UpsertStudioProblemSetupSolutionRequest(
            Guid.NewGuid(),
            StarterCode: "def solve():",
            FunctionName: "solve",
            ReferenceSolution: "def solve(): return 1"
        );
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<UpsertProblemSetupReferenceSolutionCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result<Guid>.Success(Guid.NewGuid()));

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).UpsertSetupSolutionAsync(
            problemId,
            request,
            cts.Token
        );

        _mediator.Verify(
            x =>
                x.Send(It.Is<UpsertProblemSetupReferenceSolutionCommand>(c => c.ProblemId == problemId && c.LanguageVersionId == request.LanguageVersionId && c.InitialCode == request.StarterCode && c.FunctionName == request.FunctionName && c.ReferenceSolutionCode == request.ReferenceSolution && c.RequestedByUserId == userId), cts.Token),
            Times.Once
        );
    }

    [Fact]
    public async Task SetGenerationParametersAsync_MapsRequestItemsAndPassesTheAuthenticatedUserId()
    {
        using CancellationTokenSource cts = new();
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        var request = new SetProblemGenerationParametersRequest(
            [new GenerationParameterRequestItem("nums", "integer_array", [new GenerationConstraintRequestItem("range", 0, 100, null, null), new GenerationConstraintRequestItem("length", 1, 50, null, null)])],
            OutputValueType: "integer",
            TargetCaseCount: 20,
            Seed: 12345
        );
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<SetProblemGenerationParametersCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Success());

        await ControllerFor(ControllerAssert.AuthenticatedContext(userId)).SetGenerationParametersAsync(
            problemId,
            request,
            cts.Token
        );

        _mediator.Verify(
            x =>
                x.Send(It.Is<SetProblemGenerationParametersCommand>(c => c.ProblemId == problemId && c.OutputValueType == "integer" && c.TargetCaseCount == 20 && c.Seed == 12345 && c.Parameters.Count == 1 && c.Parameters[0].Name == "nums" && c.RequestedByUserId == userId), cts.Token),
            Times.Once
        );
    }

    [Fact]
    public async Task SetSampleTestCasesAsync_MapsEveryRequestItemIntoTheServiceInput()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        var request = new SetProblemSampleTestCasesRequest(
            [
                new SampleTestCaseRequestItem(
                    "two positives",
                    [
                        new SampleTestCaseInputRequestItem("[1,2]", "integer_array"),
                        new SampleTestCaseInputRequestItem("3", "integer"),
                    ],
                    ExpectedOutputValue: "3",
                    ExpectedOutputValueType: "integer"
                ),
                new SampleTestCaseRequestItem(
                    null,
                    [new SampleTestCaseInputRequestItem("[]", "integer_array")],
                    ExpectedOutputValue: "0",
                    ExpectedOutputValueType: "integer"
                ),
            ]
        );

        SetProblemSampleTestCasesCommand? captured = null;
        _mediator
            .Setup(x => x.Send(It.IsAny<SetProblemSampleTestCasesCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result>, CancellationToken>(
                (command, _) => captured = (SetProblemSampleTestCasesCommand)command
            )
            .ReturnsAsync(Result.Success());

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext(userId))
            .SetSampleTestCasesAsync(problemId, request, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.NotNull(captured);
        Assert.Equal(problemId, captured.ProblemId);
        Assert.Equal(userId, captured.RequestedByUserId);
        Assert.Equal(2, captured.TestCases.Count);
        Assert.Equal("two positives", captured.TestCases[0].Name);
        Assert.Equal(["[1,2]", "3"], captured.TestCases[0].Inputs.Select(input => input.Value));
        Assert.Equal(["integer_array", "integer"], captured.TestCases[0].Inputs.Select(input => input.ValueType));
        Assert.Equal("3", captured.TestCases[0].ExpectedOutputValue);
        Assert.Equal("integer", captured.TestCases[0].ExpectedOutputValueType);
        Assert.Null(captured.TestCases[1].Name);
    }

    [Fact]
    public async Task SetSampleTestCasesAsync_SendsAnEmptyListWhenTheRequestCarriesNoCases()
    {
        SetProblemSampleTestCasesCommand? captured = null;
        _mediator
            .Setup(x => x.Send(It.IsAny<SetProblemSampleTestCasesCommand>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result>, CancellationToken>(
                (command, _) => captured = (SetProblemSampleTestCasesCommand)command
            )
            .ReturnsAsync(Result.Success());

        await ControllerFor(ControllerAssert.AuthenticatedContext())
            .SetSampleTestCasesAsync(
                Guid.NewGuid(),
                new SetProblemSampleTestCasesRequest([]),
                CancellationToken.None
            );

        Assert.NotNull(captured);
        Assert.Empty(captured.TestCases);
    }

    [Fact]
    public async Task SetSampleTestCasesAsync_SurfacesAValidationFailure()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<SetProblemSampleTestCasesCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Invalid(new ValidationError("TestCases", "Add at least one language setup.")));

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext())
            .SetSampleTestCasesAsync(
                Guid.NewGuid(),
                new SetProblemSampleTestCasesRequest([]),
                CancellationToken.None
            );

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task SubmitForValidationAsync_PassesTheProblemIdAndAuthenticatedUser()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        _mediator
            .Setup(x => x.Send(It.Is<SubmitProblemForValidationCommand>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext(userId))
            .SubmitForValidationAsync(problemId, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        _mediator.Verify(
            x => x.Send(It.Is<SubmitProblemForValidationCommand>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task SubmitForValidationAsync_SurfacesARejectedSubmission()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<SubmitProblemForValidationCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Invalid(new ValidationError("Status", "Already published.")));

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext())
            .SubmitForValidationAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task CancelValidationAsync_PassesTheProblemIdAndAuthenticatedUser()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        _mediator
            .Setup(x => x.Send(It.Is<CancelProblemValidationCommand>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext(userId))
            .CancelValidationAsync(problemId, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        _mediator.Verify(
            x => x.Send(It.Is<CancelProblemValidationCommand>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task CancelValidationAsync_SurfacesAProblemThatIsNotValidating()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<CancelProblemValidationCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Invalid(new ValidationError("Status", "Nothing to cancel.")));

        ActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext())
            .CancelValidationAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task GetStudioProblemDeletionImpactAsync_ReturnsTheServicesImpact()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        var impact = new ProblemDeletionImpactDto(
            SubmissionCount: 7,
            GameRoundCount: 3,
            UnfinishedGameCount: 2,
            DailyChallengeCount: 0,
            CampaignUnitCount: 0,
            PoolCount: 1
        );
        _mediator
            .Setup(x => x.Send(It.Is<GetStudioProblemDeletionImpactQuery>(c => c.ProblemId == problemId && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProblemDeletionImpactDto>.Success(impact));

        ActionResult<ProblemDeletionImpactDto> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext(userId)
        ).GetStudioProblemDeletionImpactAsync(problemId, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Equal(impact, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetStudioProblemDeletionImpactAsync_SurfacesAMissingProblem()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<GetStudioProblemDeletionImpactQuery>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result<ProblemDeletionImpactDto>.NotFound());

        ActionResult<ProblemDeletionImpactDto> result = await ControllerFor(
            ControllerAssert.AuthenticatedContext()
        ).GetStudioProblemDeletionImpactAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, ControllerAssert.StatusCodeOf(result));
    }

    [Fact]
    public async Task DeleteStudioProblemAsync_PassesTheTypedTitleAndAuthenticatedUser()
    {
        Guid problemId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        _mediator
            .Setup(x => x.Send(It.Is<DeleteProblemCommand>(c => c.ProblemId == problemId && c.ConfirmationTitle == "Count Vowels" && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        IActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext(userId))
            .DeleteStudioProblemAsync(
                problemId,
                new DeleteStudioProblemRequest("Count Vowels"),
                CancellationToken.None
            );

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf((ActionResult)result));
        _mediator.Verify(
            x => x.Send(It.Is<DeleteProblemCommand>(c => c.ProblemId == problemId && c.ConfirmationTitle == "Count Vowels" && c.RequestedByUserId == userId), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DeleteStudioProblemAsync_SurfacesAMismatchedTitle()
    {
        _mediator
            .Setup(x =>
                x.Send(It.IsAny<DeleteProblemCommand>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Result.Invalid(new ValidationError("ConfirmationTitle", "Titles do not match.")));

        IActionResult result = await ControllerFor(ControllerAssert.AuthenticatedContext())
            .DeleteStudioProblemAsync(
                Guid.NewGuid(),
                new DeleteStudioProblemRequest("wrong"),
                CancellationToken.None
            );

        Assert.Equal(StatusCodes.Status400BadRequest, ControllerAssert.StatusCodeOf((ActionResult)result));
    }
}