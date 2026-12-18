using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Api.Attributes;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Requests.User;
using StackDuel.Api.Responses.User;
using StackDuel.Application;
using StackDuel.Application.Achievements.Dtos;
using StackDuel.Application.Commands.Users.SelectUserAvatar;
using StackDuel.Application.Commands.Users.UpdateProfilePrivacy;
using StackDuel.Application.Commands.Users.UpdateUserGroups;
using StackDuel.Application.Commands.Users.UploadUserAvatar;
using StackDuel.Application.Commands.Users.UpsertUser;
using StackDuel.Application.Images;
using StackDuel.Application.Pagination;
using StackDuel.Application.Queries.Achievements.GetMyAchievements;
using StackDuel.Application.Queries.Users.GetAdminUserDetail;
using StackDuel.Application.Queries.Users.GetAdminUsersPageable;
using StackDuel.Application.Queries.Users.GetUserAvatarHistory;
using StackDuel.Application.Queries.Users.GetUserGameStats;
using StackDuel.Application.Queries.Users.GetUserProfileByUsername;
using StackDuel.Application.Users.Dtos;
using StackDuel.Application.Users.Dtos.Admin;
using StackDuel.Domain.Authorization.Rbac;
using System.Security.Claims;

namespace StackDuel.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting(WellKnownPolicies.General)]
public sealed class UserController(IMediator mediator, UserContext userContext) : ControllerBase
{
    [HttpGet]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<UserResponse> GetAccount()
    {
        if (userContext.User is null)
            return NotFound();

        return Ok(UserResponse.FromDto(userContext.User, userContext.Permissions, userContext.Roles));
    }

    [HttpPut]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpsertAccount(
        [FromBody] UpsertUserRequest request,
        CancellationToken cancellationToken
    )
    {
        string? sub = GetSub();

        if (string.IsNullOrEmpty(sub))
        {
            return this.ToActionResult(Result.Invalid(new ValidationError("sub", "User sub is missing")));
        }

        return this.ToActionResult(
            await mediator.Send(
                new UpsertUserCommand(
                    sub,
                    request.Username,
                    request.Picture,
                    request.Bio,
                    request.LanguageIds,
                    request.TenantId
                ),
                cancellationToken
            )
        );
    }

    [HttpGet("profile/{username}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetProfile(string username, CancellationToken cancellationToken)
    {
        return this.ToActionResult(
            await mediator.Send(new GetUserProfileByUsernameQuery(username, userContext.User?.Id), cancellationToken)
        );
    }

    [HttpGet("profile/{username}/stats")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserGameStatsDto>> GetGameStats(
        string username,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(new GetUserGameStatsQuery(username, userContext.User?.Id), cancellationToken)
        );
    }

    [HttpPut("profile-privacy")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> UpdateProfilePrivacy(
        [FromBody] UpdateProfilePrivacyRequest request,
        CancellationToken cancellationToken
    )
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new UpdateProfilePrivacyCommand(userContext.User.Id, request.IsPrivate), cancellationToken)
        );
    }

    [HttpPost("avatar")]
    [RequireUser]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AvatarImageLimits.MaxRequestBytes)]
    [EnableRateLimiting(WellKnownPolicies.AvatarUpload)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<string>> UploadAvatar(IFormFile? file, CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result<string>.Unauthorized());

        if (file is null || file.Length == 0)
            return this.ToActionResult(
                Result<string>.Invalid(new ValidationError(nameof(file), "A file is required."))
            );

        if (file.Length > AvatarImageLimits.MaxContentBytes)
            return this.ToActionResult(
                Result<string>.Invalid(
                    new ValidationError(
                        nameof(file),
                        $"Image must be {AvatarImageLimits.MaxContentBytes / (1024 * 1024)} MB or smaller."
                    )
                )
            );

        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);

        return this.ToActionResult(
            await mediator.Send(new UploadUserAvatarCommand(userContext.User.Id, stream.ToArray(), file.FileName), cancellationToken)
        );
    }

    [HttpGet("achievements")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MyAchievementsDto>> GetMyAchievements(CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result<MyAchievementsDto>.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new GetMyAchievementsQuery(userContext.User.Id), cancellationToken)
        );
    }

    [HttpGet("avatar-history")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UserAvatarDto>>> GetAvatarHistory(CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result<IReadOnlyList<UserAvatarDto>>.Unauthorized());

        return this.ToActionResult(await mediator.Send(new GetUserAvatarHistoryQuery(userContext.User.Id), cancellationToken));
    }

    [HttpPut("avatar/{avatarId:guid}")]
    [RequireUser]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SelectAvatar(Guid avatarId, CancellationToken cancellationToken)
    {
        if (userContext.User is null)
            return this.ToActionResult(Result.Unauthorized());

        return this.ToActionResult(
            await mediator.Send(new SelectUserAvatarCommand(userContext.User.Id, avatarId), cancellationToken)
        );
    }

    [HttpGet("admin")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminUsersPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PageResult<AdminUserDto>>> GetAdminUsers(
        [FromQuery] GetAdminUsersPageableRequest query,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(
            await mediator.Send(
                    new GetAdminUsersPageableQuery(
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

    [HttpGet("admin/{id:guid}")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.ReadAdminUsersPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDetailDto>> GetAdminUserDetail(Guid id, CancellationToken cancellationToken)
    {
        return this.ToActionResult(await mediator.Send(new GetAdminUserDetailQuery(id), cancellationToken));
    }

    [HttpPut("{id:guid}/groups")]
    [RequireUser]
    [RequirePermission(WellKnownAuthorization.UpdateAdminUserGroupsPermission)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> UpdateUserGroups(
        Guid id,
        [FromBody] UpdateUserGroupsRequest request,
        CancellationToken cancellationToken
    )
    {
        return this.ToActionResult(await mediator.Send(new UpdateUserGroupsCommand(id, request.GroupIds), cancellationToken));
    }

    private string? GetSub() => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}