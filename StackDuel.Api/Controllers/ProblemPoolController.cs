using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.Problem;
using StackDuel.Application.Pagination;
using StackDuel.Application.Problems.Dtos;
using StackDuel.Application.Commands.ProblemPools.AddProblemToPool;
using StackDuel.Application.Commands.ProblemPools.AddProblemsToPool;
using StackDuel.Application.Commands.ProblemPools.CreateProblemPool;
using StackDuel.Application.Commands.ProblemPools.RemoveProblemFromPool;
using StackDuel.Application.Commands.ProblemPools.ReorderProblemPool;
using StackDuel.Application.Queries.ProblemPools.GetOrderedProblemPoolMembers;
using StackDuel.Application.Queries.ProblemPools.GetProblemPoolMemberIds;
using StackDuel.Application.Queries.ProblemPools.GetProblemPoolMembersPaged;
using StackDuel.Application.Queries.ProblemPools.GetProblemPools;
using StackDuel.Domain.Authorization.Rbac;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
[RequireUser]
[RequirePermission(WellKnownAuthorization.ReadAdminProblemsPermission)]
public sealed class ProblemPoolController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ProblemPoolDto>>> GetPools(CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new GetProblemPoolsQuery(), cancellationToken));
    }

    [HttpGet("{poolKey}/problems")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PageResult<AdminProblemListItemDto>>> GetPoolMembers(
        string poolKey,
        [FromQuery] GetProblemPoolMembersPagedRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetProblemPoolMembersPagedQuery(
                    poolKey,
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

    [HttpGet("{poolKey}/problems/ids")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<Guid>>> GetPoolMemberIds(
        string poolKey,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new GetProblemPoolMemberIdsQuery(poolKey), cancellationToken));
    }

    [HttpGet("{poolKey}/problems/ordered")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<AdminProblemListRowDto>>> GetOrderedPoolMembers(
        string poolKey,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetOrderedProblemPoolMembersQuery(poolKey), cancellationToken)
        );
    }

    [HttpPost]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Guid>> CreatePool(
        [FromBody] CreateProblemPoolRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new CreateProblemPoolCommand(
                    request.Key,
                    request.Name,
                    request.Description
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("{poolKey}/problems/{problemId:guid}")]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> AddProblem(
        string poolKey,
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new AddProblemToPoolCommand(poolKey, problemId), cancellationToken)
        );
    }

    [HttpPost("{poolKey}/problems/bulk")]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<int>> AddProblems(
        string poolKey,
        [FromBody] AddProblemsToPoolRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new AddProblemsToPoolCommand(
                    poolKey,
                    request.ProblemIds,
                    request.SelectAllMatching,
                    request.Search,
                    request.ExcludedProblemIds
                    ),
                cancellationToken
            )
        );
    }

    [HttpPut("{poolKey}/problems/reorder")]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> ReorderPool(
        string poolKey,
        [FromBody] ReorderProblemPoolRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new ReorderProblemPoolCommand(poolKey, request.ProblemIds), cancellationToken)
        );
    }

    [HttpDelete("{poolKey}/problems/{problemId:guid}")]
    [RequirePermission(WellKnownAuthorization.UpdateAdminProblemsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Unit>> RemoveProblem(
        string poolKey,
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new RemoveProblemFromPoolCommand(poolKey, problemId), cancellationToken)
        );
    }
}