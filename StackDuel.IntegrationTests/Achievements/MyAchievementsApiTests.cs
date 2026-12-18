using StackDuel.Api.Requests.User;
using StackDuel.Application.Achievements.Dtos;
using StackDuel.Domain.Achievements.Enums;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackDuel.IntegrationTests.Achievements;

public sealed class MyAchievementsApiTests(IntegrationTestEnvironment environment) : ApiIntegrationTestBase(environment)
{
    private const string Sub = "sub-achiever-1";
    private const string Username = "achiever1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<Guid> CreateSignedInUserAsync()
    {
        HttpRequestMessage request = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", Sub);
        request.Content = JsonContent.Create(new UpsertUserRequest(Username, null, null));
        HttpResponseMessage response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await Seeder.GetUserIdBySubAsync(Sub);
    }

    private async Task<MyAchievementsDto> GetMyAchievementsAsync()
    {
        HttpResponseMessage response = await Client.SendAsync(
            AuthenticatedRequest(HttpMethod.Get, "/api/v1/user/achievements", Sub)
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        MyAchievementsDto? achievements = await response.Content.ReadFromJsonAsync<MyAchievementsDto>(JsonOptions);
        Assert.NotNull(achievements);

        return achievements!;
    }

    [Fact]
    public async Task GetMyAchievements_requires_authentication()
    {
        HttpResponseMessage response = await Client.GetAsync("/api/v1/user/achievements");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMyAchievements_reports_an_earned_achievement_as_complete()
    {
        Guid userId = await CreateSignedInUserAsync();
        Guid definitionId = await Seeder.CreateAchievementDefinitionAsync(
            "first-solve",
            "First Solve",
            criteriaThreshold: 1
        );
        DateTime earnedAt = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        await Seeder.AwardAchievementAsync(userId, definitionId, earnedAt);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        Assert.Equal(1, achievements.EarnedCount);
        Assert.Equal(1, achievements.TotalCount);
        AchievementProgressDto earned = Assert.Single(achievements.Achievements);
        Assert.Equal(definitionId, earned.Id);
        Assert.True(earned.IsEarned);
        Assert.Equal(earnedAt, earned.EarnedAt);
        Assert.Equal(100, earned.ProgressPercent);
    }

    [Fact]
    public async Task GetMyAchievements_measures_progress_against_the_users_stats()
    {
        Guid userId = await CreateSignedInUserAsync();
        await Seeder.CreateAchievementDefinitionAsync(
            "ten-solves",
            "Ten Solves",
            criteriaStat: AchievementStat.AcceptedSolveCount,
            criteriaThreshold: 10
        );
        await Seeder.SetUserStatsAsync(userId, acceptedSolveCount: 4);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        AchievementProgressDto progress = Assert.Single(achievements.Achievements);
        Assert.False(progress.IsEarned);
        Assert.Null(progress.EarnedAt);
        Assert.Equal(4, progress.CurrentValue);
        Assert.Equal(10, progress.Threshold);
        Assert.Equal(40, progress.ProgressPercent);
        Assert.Equal(0, achievements.EarnedCount);
    }

    [Fact]
    public async Task GetMyAchievements_reports_zero_progress_when_the_user_has_no_stats_row_yet()
    {
        await CreateSignedInUserAsync();
        await Seeder.CreateAchievementDefinitionAsync("ten-solves", "Ten Solves", criteriaThreshold: 10);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        AchievementProgressDto progress = Assert.Single(achievements.Achievements);
        Assert.Equal(0, progress.CurrentValue);
        Assert.Equal(0, progress.ProgressPercent);
    }

    [Fact]
    public async Task GetMyAchievements_hides_unearned_secrets_but_still_counts_them()
    {
        Guid userId = await CreateSignedInUserAsync();
        Guid revealedId = await Seeder.CreateAchievementDefinitionAsync(
            "revealed-secret",
            "Revealed Secret",
            isSecret: true
        );
        await Seeder.CreateAchievementDefinitionAsync("hidden-secret", "Hidden Secret", isSecret: true);
        await Seeder.AwardAchievementAsync(userId, revealedId);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        Assert.Equal(1, achievements.HiddenSecretCount);
        Assert.Equal(2, achievements.TotalCount);
        AchievementProgressDto revealed = Assert.Single(achievements.Achievements);
        Assert.Equal(revealedId, revealed.Id);
        Assert.True(revealed.IsSecret);
    }

    [Fact]
    public async Task GetMyAchievements_omits_retired_definitions()
    {
        await CreateSignedInUserAsync();
        await Seeder.CreateAchievementDefinitionAsync("live-one", "Live One");
        await Seeder.CreateAchievementDefinitionAsync("retired-one", "Retired One", isActive: false);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        Assert.Equal(1, achievements.TotalCount);
        Assert.Equal("live-one", Assert.Single(achievements.Achievements).Code);
    }

    [Fact]
    public async Task GetMyAchievements_does_not_leak_another_users_awards()
    {
        await CreateSignedInUserAsync();
        Guid definitionId = await Seeder.CreateAchievementDefinitionAsync("first-solve", "First Solve");

        HttpRequestMessage otherUserRequest = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", "sub-achiever-2");
        otherUserRequest.Content = JsonContent.Create(new UpsertUserRequest("achiever2", null, null));
        await Client.SendAsync(otherUserRequest);
        Guid otherUserId = await Seeder.GetUserIdBySubAsync("sub-achiever-2");
        await Seeder.AwardAchievementAsync(otherUserId, definitionId);

        MyAchievementsDto achievements = await GetMyAchievementsAsync();

        Assert.Equal(0, achievements.EarnedCount);
        Assert.False(Assert.Single(achievements.Achievements).IsEarned);
    }
}