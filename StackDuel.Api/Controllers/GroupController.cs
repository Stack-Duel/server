using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Application.Groups.Dtos;
using StackDuel.Application.Queries.Groups.GetGroups;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class GroupController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminUsersPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<GroupDto>>> GetGroups(CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new GetGroupsQuery(), cancellationToken));
    }
}