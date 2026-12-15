using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Audit;
using StackDuel.Application.Audit.Dtos;
using StackDuel.Application.Pagination;
using StackDuel.Application.Queries.Audit.GetAuditLogPageable;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/audit-log")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class AuditLogController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminAuditLogPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PageResult<AuditLogEntryDto>>> GetAuditLog(
        [FromQuery] GetAuditLogPageableRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                new GetAuditLogPageableQuery(
                    new PaginationRequest
                    {
                        Page = query.Page,
                        Size = query.Size,
                        Timestamp = query.Timestamp,
                    }
                ),
                cancellationToken
            )
        );
    }
}
