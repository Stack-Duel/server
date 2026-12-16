using Ardalis.Result;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using StackDuel.Application.Queries.Permissions.GetUserAccessContext;
using StackDuel.Application.Users.Dtos;

namespace StackDuel.Application.Services.Users;

public interface IUserAccessContextCache
{
    Task<Result<UserAccessContextDto>> GetBySubAsync(string sub, CancellationToken cancellationToken);

    void Invalidate(string sub);
}

internal sealed class UserAccessContextCache(IMediator mediator, IMemoryCache cache) : IUserAccessContextCache
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    private static string CacheKey(string sub) => $"user-access-context:{sub}";

    public async Task<Result<UserAccessContextDto>> GetBySubAsync(string sub, CancellationToken cancellationToken)
    {
        string cacheKey = CacheKey(sub);
        if (cache.TryGetValue(cacheKey, out Result<UserAccessContextDto>? cached) && cached is not null)
            return cached;

        var result = await mediator.Send(new GetUserAccessContextQuery(sub), cancellationToken);
        if (result.IsSuccess)
            cache.Set(cacheKey, result, CacheDuration);

        return result;
    }

    public void Invalidate(string sub) => cache.Remove(CacheKey(sub));
}