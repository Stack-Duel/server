using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Problem;
using StackDuel.Application;
using StackDuel.Application.Commands.Problems.SetProblemSampleTestCases;
using StackDuel.Application.Pagination;
using StackDuel.Application.Problems.Dtos;
using StackDuel.Application.Commands.Problems.AddProblemSetup;
using StackDuel.Application.Commands.Problems.CreateDraftProblem;
using StackDuel.Application.Commands.Problems.SetProblemGenerationParameters;
using StackDuel.Application.Commands.Problems.SetProblemReaction;
using StackDuel.Application.Commands.Problems.SetProblemSampleTestCases;
using StackDuel.Application.Commands.Problems.SubmitProblemForValidation;
using StackDuel.Application.Commands.Problems.UpdateProblem;
using StackDuel.Application.Commands.Problems.UpsertProblemSetupReferenceSolution;
using StackDuel.Application.Queries.Problems.GetAdminProblemDetail;
using StackDuel.Application.Queries.Problems.GetAdminProblemsPageable;
using StackDuel.Application.Queries.Problems.GetMyProblems;
using StackDuel.Application.Queries.Problems.GetMyProblemsMetadata;
using StackDuel.Application.Queries.Problems.GetProblemById;
using StackDuel.Application.Queries.Problems.GetProblemBySlug;
using StackDuel.Application.Queries.Problems.GetProblemReactionSummary;
using StackDuel.Application.Queries.Problems.GetProblemSetup;
using StackDuel.Application.Queries.Problems.GetProblemsPageable;
using StackDuel.Application.Queries.Submissions.GetSubmissionsByProblemSlug;
using StackDuel.Application.Submissions.Dtos;
using StackDuel.Domain.Authorization.Rbac;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class ProblemController(
    IMediator mediator,
    UserContext userContext
) : ControllerBase
{
    [HttpGet("{slug}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemWithSetupsDto>> GetProblemBySlug(
        string slug,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetProblemBySlugQuery(slug), cancellationToken));
    }

    [HttpGet("by-id/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemWithSetupsDto>> GetProblemById(
        Guid id,
        [FromQuery] Guid? gameId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetProblemByIdQuery(id, gameId, userContext.User?.Id), cancellationToken)
        );
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResult<ProblemDto>>> GetProblems(
        [FromQuery] GetProblemsPageableRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetProblemsPageableQuery(
                    new PaginationRequest
                    {
                        Page = query.Page,
                        Size = query.Size,
                        Timestamp = query.Timestamp,
                    },
                    query.Search
                    ),
                cancellationToken
            )
        );
    }

    [HttpGet("mine")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<MyProblemListItemDto>>> GetMyProblems(
        [FromQuery] GetMyProblemsRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetMyProblemsQuery(
                    new GetMyProblemsInput(
                        new PaginationRequest
                        {
                            Page = query.Page,
                            Size = query.Size,
                            Timestamp = query.Timestamp,
                        },
                        query.Statuses ?? [],
                        query.Search
                    )
                    ),
                cancellationToken
            )
        );
    }

    [HttpGet("mine/metadata")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MyProblemsMetadataDto>> GetMyProblemsMetadata(CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new GetMyProblemsMetadataQuery(), cancellationToken));
    }

    [HttpGet("{slug}/setup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemSetupDto>> GetProblemSetup(
        string slug,
        [FromQuery] Guid languageVersionId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetProblemSetupQuery(slug, languageVersionId), cancellationToken)
        );
    }

    [HttpGet("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<AdminProblemListItemDto>>> GetAdminProblems(
        [FromQuery] GetAdminProblemsPageableRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetAdminProblemsPageableQuery(
                    new PaginationRequest
                    {
                        Page = query.Page,
                        Size = query.Size,
                        Timestamp = query.Timestamp,
                    },
                    query.Search
                    ),
                cancellationToken
            )
        );
    }

    [HttpGet("admin/{problemId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProblemDetailDto>> GetAdminProblemDetail(
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetAdminProblemDetailQuery(problemId), cancellationToken));
    }

    [HttpPut("admin/{problemId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateProblem(
        Guid problemId,
        [FromBody] UpdateProblemRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpdateProblemCommand(
                    problemId,
                    request.Title,
                    request.Question,
                    request.Difficulty,
                    request.TimeLimitMs,
                    request.MemoryLimitMb,
                    request.Tags,
                    request.Status
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [EnableRateLimiting(WellKnownPolicies.ProblemCreation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Guid>> CreateProblemAsync(
        [FromBody] CreateDraftProblemRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new CreateDraftProblemCommand(
                    new CreateDraftProblemInput(
                        request.Title,
                        request.Question,
                        request.Tags,
                        request.Difficulty,
                        request.TimeLimitMs,
                        request.MemoryLimitMb,
                        request.TrackId
                    )
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("admin/{problemId:guid}/setups")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> AddSetup(
        Guid problemId,
        [FromBody] AddProblemSetupRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new AddProblemSetupCommand(problemId, request.LanguageVersionId), cancellationToken)
        );
    }

    [HttpPut("admin/{problemId:guid}/setups/reference-solution")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> UpsertSetupReferenceSolution(
        Guid problemId,
        [FromBody] UpsertProblemSetupReferenceSolutionRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpsertProblemSetupReferenceSolutionCommand(
                    problemId,
                    request.LanguageVersionId,
                    request.InitialCode,
                    request.FunctionName,
                    request.ReferenceSolutionCode
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{problemId:guid}/generation-parameters")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetGenerationParameters(
        Guid problemId,
        [FromBody] SetProblemGenerationParametersRequest request,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<GenerationParameterSpec> parameters =
        [
            .. request.Parameters.Select(p => new GenerationParameterSpec(
                p.Name,
                p.ValueType,
                p.Min,
                p.Max,
                p.LengthMin,
                p.LengthMax,
                p.Charset
            )),
        ];

        return this.ToActionResult(
            await mediator.Send(
                    new SetProblemGenerationParametersCommand(
                    problemId,
                    parameters,
                    request.OutputValueType,
                    request.TargetCaseCount,
                    request.Seed
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{problemId:guid}/sample-test-cases")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetSampleTestCases(
        Guid problemId,
        [FromBody] SetProblemSampleTestCasesRequest request,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<SampleTestCaseDto> testCases =
        [
            .. request.TestCases.Select(tc => new SampleTestCaseDto(
                tc.Name,
                [.. tc.Inputs.Select(i => new SampleTestCaseInputDto(i.Value, i.ValueType))],
                tc.ExpectedOutputValue,
                tc.ExpectedOutputValueType
            )),
        ];

        return this.ToActionResult(
            await mediator.Send(new SetProblemSampleTestCasesCommand(problemId, testCases), cancellationToken)
        );
    }

    [HttpPost("admin/{problemId:guid}/submit-for-validation")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.SubmitAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SubmitForValidation(Guid problemId, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new SubmitProblemForValidationCommand(problemId), cancellationToken));
    }

    [HttpGet("{problemId:guid}/reaction")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemReactionSummaryDto>> GetProblemReaction(
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetProblemReactionSummaryQuery(problemId, userContext.User?.Id), cancellationToken)
        );
    }

    [HttpPost("{problemId:guid}/reaction")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemReactionSummaryDto>> SetProblemReaction(
        Guid problemId,
        [FromBody] SetProblemReactionRequest request,
        CancellationToken cancellationToken
    )
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(
                    new SetProblemReactionCommand(
                    problemId,
                    userContext.User.Id,
                    request.ReactionTypeKey
                    ),
                cancellationToken
            )
        );
    }

    [HttpGet("{slug}/submissions")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ViewSubmissionPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PageResult<ProblemSubmissionDto>>> GetSubmissions(
        string slug,
        [FromQuery] GetProblemSubmissionsRequest query,
        CancellationToken cancellationToken
    )
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(
                    new GetSubmissionsByProblemSlugQuery(
                    slug,
                    new PaginationRequest
                    {
                        Page = query.Page,
                        Size = query.Size,
                        Timestamp = query.Timestamp,
                    },
                    userContext.User.Id,
                    query.Type,
                    query.SortBy
                    ),
                cancellationToken
            )
        );
    }
}