using Ardalis.Result;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StackDuel.Application.Games.Dtos;
using StackDuel.Application.Notifications;
using StackDuel.Application.Queries.Games.GetGameAccess;
using StackDuel.Application.Queries.Games.GetGameState;
using StackDuel.Application.Queries.Users.GetUserBySub;
using StackDuel.Domain.Games;
using StackDuel.Domain.Games.Enums;
using System.Security.Claims;

namespace StackDuel.Api.Hubs;

/// <summary>
/// The one hub a signed-in player holds. Game rooms and per-player delivery share a connection because a browser pays for
/// each hub it opens and the hosted SignalR tier caps concurrent connections, not messages.
/// Resolving the caller once on connect also means the game methods never re-query for an id.
/// </summary>
[Authorize]
public sealed partial class PlayerHub(
    IMediator mediator,
    IGameNotificationService gameNotificationService,
    ILogger<PlayerHub> logger
) : Hub
{
    private const string UserIdItemKey = "stackduel:userId";

    private const string LastReactionItemKey = "stackduel:lastReactionAt";

    private static readonly TimeSpan ReactionCooldown = TimeSpan.FromMilliseconds(750);

    public static string GroupNameFor(Guid gameId) => $"game:{gameId}";

    public static string UserGroupName(Guid userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        Guid? userId = await ResolveUserIdAsync();
        if (!userId.HasValue)
        {
            LogUnresolvedAccount(Context.ConnectionId);
            throw new HubException("Unable to resolve the caller's account.");
        }

        Context.Items[UserIdItemKey] = userId.Value;
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroupName(userId.Value), Context.ConnectionAborted);

        await base.OnConnectedAsync();
    }

    public async Task JoinGame(Guid gameId)
    {
        if (gameId == Guid.Empty)
        {
            throw new HubException("A game id is required.");
        }

        Guid userId = await RequireUserIdAsync();

        Result<GameStateDto> result = await mediator.Send(
            new GetGameStateQuery(gameId, userId),
            Context.ConnectionAborted
        );

        if (!result.IsSuccess)
        {
            LogJoinDenied(gameId, userId, result.Status);
            throw new HubException("You don't have access to that game.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupNameFor(gameId), Context.ConnectionAborted);
    }

    public async Task LeaveGame(Guid gameId)
    {
        if (gameId == Guid.Empty)
        {
            throw new HubException("A game id is required.");
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupNameFor(gameId), Context.ConnectionAborted);
    }

    public async Task SendReaction(Guid gameId, string emoji)
    {
        if (gameId == Guid.Empty)
        {
            throw new HubException("A game id is required.");
        }

        if (!GameReactionEmojis.Allowed.Contains(emoji))
        {
            throw new HubException("Unsupported reaction.");
        }

        Guid userId = await RequireUserIdAsync();

        if (IsCoolingDown())
        {
            throw new HubException("You're sending reactions too quickly.");
        }

        Result<GameAccessDto> result = await mediator.Send(
            new GetGameAccessQuery(gameId, userId),
            Context.ConnectionAborted
        );

        if (!result.IsSuccess)
        {
            LogReactionDenied(gameId, userId, result.Status);
            throw new HubException("You don't have access to that game.");
        }

        if (result.Value.Status != GameStatus.Running)
        {
            throw new HubException("Reactions are only available while the game is running.");
        }

        Context.Items[LastReactionItemKey] = DateTime.UtcNow;

        await gameNotificationService.NotifyGameParticipantReactedAsync(gameId, userId, emoji, DateTime.UtcNow);
    }

    private bool IsCoolingDown()
    {
        if (Context.Items.TryGetValue(LastReactionItemKey, out object? lastSentAt) && lastSentAt is DateTime sentAt)
        {
            return DateTime.UtcNow - sentAt < ReactionCooldown;
        }

        return false;
    }

    private async Task<Guid> RequireUserIdAsync()
    {
        if (Context.Items.TryGetValue(UserIdItemKey, out object? cached) && cached is Guid cachedUserId)
        {
            return cachedUserId;
        }

        Guid? userId = await ResolveUserIdAsync();
        if (!userId.HasValue)
        {
            throw new HubException("Unable to resolve the caller's account.");
        }

        Context.Items[UserIdItemKey] = userId.Value;
        return userId.Value;
    }

    private async Task<Guid?> ResolveUserIdAsync()
    {
        string? sub = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(sub))
        {
            return null;
        }

        var result = await mediator.Send(new GetUserBySubQuery(sub), Context.ConnectionAborted);
        return result.IsSuccess ? result.Value.Id : null;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Rejected hub connection {ConnectionId}: the caller's account could not be resolved."
    )]
    private partial void LogUnresolvedAccount(string connectionId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Connection denied join to game {GameId} group for user {UserId}: {Status}."
    )]
    private partial void LogJoinDenied(Guid gameId, Guid userId, ResultStatus status);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Reaction denied for game {GameId} from user {UserId}: {Status}."
    )]
    private partial void LogReactionDenied(Guid gameId, Guid userId, ResultStatus status);
}