using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.Authorization;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Campaign;
using StackDuel.Application;
using StackDuel.Application.Campaigns.Dtos;
using StackDuel.Application.Pagination;
using StackDuel.Application.Commands.Campaigns.AddCampaignModule;
using StackDuel.Application.Commands.Campaigns.AddCampaignUnit;
using StackDuel.Application.Commands.Campaigns.ArchiveCampaign;
using StackDuel.Application.Commands.Campaigns.CompleteUnit;
using StackDuel.Application.Commands.Campaigns.CreateCampaign;
using StackDuel.Application.Commands.Campaigns.EnrollInCampaign;
using StackDuel.Application.Commands.Campaigns.PublishCampaign;
using StackDuel.Application.Commands.Campaigns.SetCampaignPrerequisites;
using StackDuel.Application.Commands.Campaigns.SetUnitProblems;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignDetails;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignModule;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignUnit;
using StackDuel.Application.Queries.Campaigns.GetAdminCampaignDetail;
using StackDuel.Application.Queries.Campaigns.GetAdminCampaignsPageable;
using StackDuel.Application.Queries.Campaigns.GetCampaignBySlug;
using StackDuel.Application.Queries.Campaigns.GetCampaignPath;
using StackDuel.Application.Queries.Campaigns.GetMyCampaignProgress;
using StackDuel.Application.Queries.Campaigns.GetMyEnrollments;
using StackDuel.Application.Queries.Campaigns.GetMyLearningStats;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
[RequireFeature(WellKnownFeatures.Campaigns)]
public sealed class CampaignController(IMediator mediator, UserContext userContext) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CampaignSummaryDto>>> GetCampaignPath(
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetCampaignPathQuery(), cancellationToken));
    }

    [HttpGet("{slug}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CampaignDto>> GetCampaignBySlug(string slug, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new GetCampaignBySlugQuery(slug), cancellationToken));
    }

    [HttpGet("progress")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UserCampaignProgressDto>>> GetMyEnrollments(
        CancellationToken cancellationToken
    )
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(await mediator.Send(new GetMyEnrollmentsQuery(userContext.User.Id), cancellationToken));
    }

    [HttpGet("stats")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserLearningStatsDto>> GetMyLearningStats(CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new GetMyLearningStatsQuery(userContext.User.Id), cancellationToken)
        );
    }

    [HttpGet("{campaignId:guid}/progress")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserCampaignProgressDto>> GetMyCampaignProgress(
        Guid campaignId,
        CancellationToken cancellationToken
    )
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new GetMyCampaignProgressQuery(campaignId, userContext.User.Id), cancellationToken)
        );
    }

    [HttpPost("{campaignId:guid}/enroll")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> EnrollInCampaign(Guid campaignId, CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new EnrollInCampaignCommand(campaignId, userContext.User.Id), cancellationToken)
        );
    }

    [HttpPost("units/{unitId:guid}/complete")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> CompleteUnit(Guid unitId, CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new CompleteUnitCommand(unitId, userContext.User.Id), cancellationToken)
        );
    }

    [HttpGet("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<AdminCampaignListItemDto>>> GetAdminCampaigns(
        [FromQuery] GetAdminCampaignsPageableRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetAdminCampaignsPageableQuery(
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

    [HttpGet("admin/{campaignId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CampaignDto>> GetAdminCampaignDetail(
        Guid campaignId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetAdminCampaignDetailQuery(campaignId), cancellationToken));
    }

    [HttpPost("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Guid>> CreateCampaign(
        [FromBody] CreateCampaignRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new CreateCampaignCommand(
                    request.Title,
                    request.Description,
                    request.Difficulty
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{campaignId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> UpdateCampaignDetails(
        Guid campaignId,
        [FromBody] UpdateCampaignDetailsRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpdateCampaignDetailsCommand(
                    campaignId,
                    request.Title,
                    request.Description,
                    request.Difficulty,
                    request.IconKey
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("admin/{campaignId:guid}/publish")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> PublishCampaign(Guid campaignId, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new PublishCampaignCommand(campaignId), cancellationToken));
    }

    [HttpPost("admin/{campaignId:guid}/archive")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> ArchiveCampaign(Guid campaignId, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new ArchiveCampaignCommand(campaignId), cancellationToken));
    }

    [HttpPut("admin/{campaignId:guid}/prerequisites")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> SetCampaignPrerequisites(
        Guid campaignId,
        [FromBody] SetCampaignPrerequisitesRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new SetCampaignPrerequisitesCommand(
                    campaignId,
                    request.RequiredCampaignIds
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("admin/{campaignId:guid}/modules")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> AddCampaignModule(
        Guid campaignId,
        [FromBody] AddCampaignModuleRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new AddCampaignModuleCommand(
                    campaignId,
                    request.Title,
                    request.Description
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{campaignId:guid}/modules/{moduleId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> UpdateCampaignModule(
        Guid campaignId,
        Guid moduleId,
        [FromBody] UpdateCampaignModuleRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpdateCampaignModuleCommand(
                    campaignId,
                    moduleId,
                    request.Title,
                    request.Description
                    ),
                cancellationToken
            )
        );
    }

    [HttpPost("admin/{campaignId:guid}/modules/{moduleId:guid}/units")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Guid>> AddCampaignUnit(
        Guid campaignId,
        Guid moduleId,
        [FromBody] AddCampaignUnitRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new AddCampaignUnitCommand(
                    campaignId,
                    moduleId,
                    request.Title,
                    request.Content,
                    request.UnitType,
                    request.EstimatedMinutes
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{campaignId:guid}/modules/{moduleId:guid}/units/{unitId:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> UpdateCampaignUnit(
        Guid campaignId,
        Guid moduleId,
        Guid unitId,
        [FromBody] UpdateCampaignUnitRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new UpdateCampaignUnitCommand(
                    campaignId,
                    moduleId,
                    unitId,
                    request.Title,
                    request.Content,
                    request.UnitType,
                    request.EstimatedMinutes
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("admin/{campaignId:guid}/modules/{moduleId:guid}/units/{unitId:guid}/problems")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ManageAdminCampaignsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> SetUnitProblems(
        Guid campaignId,
        Guid moduleId,
        Guid unitId,
        [FromBody] SetUnitProblemsRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new SetUnitProblemsCommand(
                    campaignId,
                    moduleId,
                    unitId,
                    request.ProblemIds
                    ),
                cancellationToken
            )
        );
    }
}