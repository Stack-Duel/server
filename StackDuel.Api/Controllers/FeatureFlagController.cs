using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.FeatureFlags;
using StackDuel.Application;
using StackDuel.Application.FeatureFlags.Dtos;
using StackDuel.Application.Commands.FeatureFlags.CreateFeatureFlag;
using StackDuel.Application.Commands.FeatureFlags.RemoveFeatureFlagGroupOverride;
using StackDuel.Application.Commands.FeatureFlags.RemoveFeatureFlagUserOverride;
using StackDuel.Application.Commands.FeatureFlags.SetFeatureFlagGroupOverride;
using StackDuel.Application.Commands.FeatureFlags.SetFeatureFlagUserOverride;
using StackDuel.Application.Commands.FeatureFlags.UpdateFeatureFlagDefault;
using StackDuel.Application.Commands.FeatureFlags.UpdateFeatureFlagRollout;
using StackDuel.Application.Queries.FeatureFlags.GetFeatureFlagByKey;
using StackDuel.Application.Queries.FeatureFlags.GetFeatureFlags;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/feature-flag")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class FeatureFlagController(UserContext userContext, IMediator mediator)
    : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyDictionary<string, bool>> GetFlags() => Ok(userContext.Flags);

    [HttpGet("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<FeatureFlagAdminDto>>> GetAdminFlags(
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new GetFeatureFlagsQuery(), cancellationToken));

    [HttpGet("admin/{key}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FeatureFlagAdminDto>> GetAdminFlag(
        string key,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new GetFeatureFlagByKeyQuery(key), cancellationToken));

    [HttpPost("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Guid>> CreateFlag(
        [FromBody] CreateFeatureFlagRequest request,
        CancellationToken cancellationToken
    ) =>
        this.ToActionResult(
            await mediator.Send(
                    new CreateFeatureFlagCommand(
                    request.Key,
                    request.Name,
                    request.Description,
                    request.DefaultEnabled
                    ),
                cancellationToken
            )
        );

    [HttpPut("admin/{id:guid}/default")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateDefault(
        Guid id,
        [FromBody] UpdateFeatureFlagDefaultRequest request,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new UpdateFeatureFlagDefaultCommand(id, request.DefaultEnabled), cancellationToken));

    [HttpPut("admin/{id:guid}/rollout")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateRollout(
        Guid id,
        [FromBody] UpdateFeatureFlagRolloutRequest request,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new UpdateFeatureFlagRolloutCommand(id, request.RolloutPercentage), cancellationToken));

    [HttpPut("admin/{id:guid}/user-overrides/{userId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetUserOverride(
        Guid id,
        Guid userId,
        [FromBody] SetFeatureFlagOverrideRequest request,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new SetFeatureFlagUserOverrideCommand(id, userId, request.Effect), cancellationToken));

    [HttpDelete("admin/{id:guid}/user-overrides/{userId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemoveUserOverride(Guid id, Guid userId, CancellationToken cancellationToken) =>
        this.ToActionResult(await mediator.Send(new RemoveFeatureFlagUserOverrideCommand(id, userId), cancellationToken));

    [HttpPut("admin/{id:guid}/group-overrides/{groupId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetGroupOverride(
        Guid id,
        Guid groupId,
        [FromBody] SetFeatureFlagOverrideRequest request,
        CancellationToken cancellationToken
    ) => this.ToActionResult(await mediator.Send(new SetFeatureFlagGroupOverrideCommand(id, groupId, request.Effect), cancellationToken));

    [HttpDelete("admin/{id:guid}/group-overrides/{groupId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageFeatureFlagsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemoveGroupOverride(Guid id, Guid groupId, CancellationToken cancellationToken) =>
        this.ToActionResult(await mediator.Send(new RemoveFeatureFlagGroupOverrideCommand(id, groupId), cancellationToken));
}