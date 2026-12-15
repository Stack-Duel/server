using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.DailyChallenge;
using StackDuel.Application;
using StackDuel.Application.DailyChallenges.Dtos;
using StackDuel.Application.Commands.DailyChallenges.UpdateDailyChallenge;
using StackDuel.Application.Queries.DailyChallenges.GetTodaysDailyChallenge;
using StackDuel.Application.Queries.DailyChallenges.GetUpcomingDailyChallenges;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class DailyChallengeController(IMediator mediator, UserContext userContext)
    : ControllerBase
{
    [HttpGet("today")]
    [RequireUser]
    [ProducesResponseType(typeof(TodaysDailyChallengeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TodaysDailyChallengeDto>> GetTodaysChallenge(CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result<TodaysDailyChallengeDto>.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new GetTodaysDailyChallengeQuery(userContext.User.Id), cancellationToken)
        );
    }

    [HttpGet("admin/upcoming")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<UpcomingDailyChallengeDto>>> GetUpcomingChallenges(
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetUpcomingDailyChallengesQuery(), cancellationToken));
    }

    [HttpPut("admin/{date}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> UpdateChallenge(
        DateOnly date,
        [FromBody] UpdateDailyChallengeRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new UpdateDailyChallengeCommand(date, request.ProblemId), cancellationToken)
        );
    }
}