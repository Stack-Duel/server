using StackDuel.Application.Users.Dtos;

namespace StackDuel.Application.Users;

public interface IUserStatsReadRepository
{
    Task<UserStatsDto> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
