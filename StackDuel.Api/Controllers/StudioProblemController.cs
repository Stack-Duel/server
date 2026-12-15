using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Problem;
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
using StackDuel.Application;
using StackDuel.Application.Queries.StudioProblems.GetInitialStudioProblemSetups;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemById;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemDeletionImpact;
using StackDuel.Application.Queries.StudioProblems.GetStudioProblemSetups;
using StackDuel.Application.Commands.Problems.DeleteProblem;
using StackDuel.Application.Commands.Problems.SetProblemSampleTestCases;
using StackDuel.Application.Problems.Dtos;
using StackDuel.Application.StudioProblems.Dtos;
using StackDuel.Domain.Authorization.Rbac;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/studio/problems")]
[EnableRateLimiting(WellKnownPolicies.General)]
[RequireUser]
[RequirePermission(WellKnownAuthorization.ReadStudioProblemsPermission)]
public sealed class StudioProblemController(IMediator mediator, UserContext userContext)
    : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudioProblemDetailsDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return this.ToActionResult(
            await mediator.Send(new GetStudioProblemByIdQuery(id, userContext.User!.Id), cancellationToken)
        );
    }

    [HttpGet("initial-values")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<InitialStudioProblemSetupDto>> GetInitialStudioProblemAsync(
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetInitialStudioProblemSetupsQuery(), cancellationToken));
    }

    [HttpGet("{id:guid}/setups")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<StudioProblemDetailsSetupDto>>> GetSetupsAsync(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetStudioProblemSetupsQuery(id, userContext.User!.Id), cancellationToken)
        );
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateMetadataAsync(
        Guid id,
        [FromBody] UpdateStudioProblemMetadataRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpdateProblemCommand(
                    id,
                    request.Title,
                    request.Question,
                    request.Difficulty,
                    request.TimeLimitMs,
                    request.MemoryLimitMb,
                    request.Tags,
                    Status: null,
                    RequestedByUserId: userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("{id:guid}/setups")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> AddSetupAsync(
        Guid id,
        [FromBody] AddProblemSetupRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new AddProblemSetupCommand(
                    id,
                    request.LanguageVersionId,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpDelete("{id:guid}/setups/{languageVersionId:guid}")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemoveSetupAsync(
        Guid id,
        Guid languageVersionId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new RemoveProblemSetupCommand(
                    id,
                    languageVersionId,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("{id:guid}/setups/reference-solution")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> UpsertSetupSolutionAsync(
        Guid id,
        [FromBody] UpsertStudioProblemSetupSolutionRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpsertProblemSetupReferenceSolutionCommand(
                    id,
                    request.LanguageVersionId,
                    request.StarterCode,
                    request.FunctionName,
                    request.ReferenceSolution,
                    RequestedByUserId: userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("{id:guid}/generation-parameters")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetGenerationParametersAsync(
        Guid id,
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
                    id,
                    parameters,
                    request.OutputValueType,
                    request.TargetCaseCount,
                    request.Seed,
                    RequestedByUserId: userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("{id:guid}/sample-test-cases")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetSampleTestCasesAsync(
        Guid id,
        [FromBody] SetProblemSampleTestCasesRequest request,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<SampleTestCaseDto> testCases =
        [
            .. request.TestCases.Select(testCase => new SampleTestCaseDto(
                testCase.Name,
                [.. testCase.Inputs.Select(input => new SampleTestCaseInputDto(input.Value, input.ValueType))],
                testCase.ExpectedOutputValue,
                testCase.ExpectedOutputValueType
            )),
        ];

        return this.ToActionResult(
            await mediator.Send(
                    new SetProblemSampleTestCasesCommand(
                    id,
                    testCases,
                    RequestedByUserId: userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("{id:guid}/submit-for-validation")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SubmitForValidationAsync(Guid id, CancellationToken cancellationToken)
    {
        return this.ToActionResult(
            await mediator.Send(
                    new SubmitProblemForValidationCommand(
                    id,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("{id:guid}/cancel-validation")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CancelValidationAsync(Guid id, CancellationToken cancellationToken)
    {
        return this.ToActionResult(
            await mediator.Send(
                    new CancelProblemValidationCommand(
                    id,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost]
    [RequirePermission(WellKnownAuthorization.CreateAdminProblemsPermission)]
    [EnableRateLimiting(WellKnownPolicies.ProblemCreation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Guid>> CreateAsync(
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

    [HttpGet("{id:guid}/deletion-impact")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProblemDeletionImpactDto>> GetStudioProblemDeletionImpactAsync(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetStudioProblemDeletionImpactQuery(
                    id,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(WellKnownAuthorization.UpdateStudioProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteStudioProblemAsync(
        Guid id,
        [FromBody] DeleteStudioProblemRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new DeleteProblemCommand(
                    id,
                    request.ConfirmationTitle,
                    userContext.User!.Id
                    ),
                cancellationToken
            )
        );
    }
}