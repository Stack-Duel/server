using StackDuel.Application.Achievements.Dtos;

namespace StackDuel.Application.Queries.Achievements.GetMyAchievements;

public sealed record GetMyAchievementsQuery(Guid UserId) : IQuery<MyAchievementsDto>;