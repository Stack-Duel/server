using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Problem.RequiredLanguages;
using StackDuel.Application.Commands.Problems.RequiredLanguages.AddRequiredProblemLanguage;
using StackDuel.Application.Commands.Problems.RequiredLanguages.RemoveRequiredProblemLanguage;
using StackDuel.Application.Problems.RequiredLanguages.Dtos;
using StackDuel.Application.Queries.Problems.GetRequiredProblemLanguages;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/problem-required-language")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class RequiredProblemLanguageController(IMediator mediator)
    : ControllerBase
{
    [HttpGet("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageRequiredProblemLanguagesPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<RequiredProblemLanguageAdminDto>>> GetAll(
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new GetRequiredProblemLanguagesQuery(), cancellationToken));

    [HttpPost("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageRequiredProblemLanguagesPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Guid>> Add(
        [FromBody] AddRequiredProblemLanguageRequest request,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new AddRequiredProblemLanguageCommand(request.LanguageVersionId), cancellationToken));

    [HttpDelete("admin/{id:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageRequiredProblemLanguagesPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Remove(Guid id, CancellationToken cancellationToken) =>
        this.ToActionResult(await mediator.Send(new RemoveRequiredProblemLanguageCommand(id), cancellationToken));
}