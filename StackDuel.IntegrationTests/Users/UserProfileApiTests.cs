using StackDuel.Api.Requests.User;
using StackDuel.Application.Users.Dtos;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackDuel.IntegrationTests.Users;

public sealed class UserProfileApiTests(IntegrationTestEnvironment environment) : ApiIntegrationTestBase(environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task GetProfile_returns_profile_for_an_existing_username()
    {
        const string sub = "sub-henry-1";
        HttpRequestMessage createRequest = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        createRequest.Content = JsonContent.Create(new UpsertUserRequest("henry9", null, "hello there"));
        HttpResponseMessage createResponse = await Client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        HttpResponseMessage response = await Client.GetAsync("/api/v1/user/profile/henry9");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        UserProfileDto? profile = await response.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions);
        Assert.NotNull(profile);
        Assert.Equal("henry9", profile!.Username);
        Assert.Equal("hello there", profile.Bio);
    }

    [Fact]
    public async Task GetProfile_returns_not_found_for_an_unknown_username()
    {
        HttpResponseMessage response = await Client.GetAsync("/api/v1/user/profile/no-such-user");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProfile_lists_earned_achievements_newest_first()
    {
        const string sub = "sub-henry-2";
        Guid userId = await CreateProfileAsync(sub, "henry10");
        Guid firstSolveId = await Seeder.CreateAchievementDefinitionAsync("first-solve", "First Solve");
        Guid polyglotId = await Seeder.CreateAchievementDefinitionAsync("polyglot", "Polyglot");
        await Seeder.AwardAchievementAsync(userId, firstSolveId, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        await Seeder.AwardAchievementAsync(userId, polyglotId, new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc));

        UserProfileDto profile = await GetProfileAsync("henry10");

        Assert.NotNull(profile.Achievements);
        Assert.Equal(["polyglot", "first-solve"], profile.Achievements!.Select(a => a.Code));
    }

    [Fact]
    public async Task GetProfile_returns_no_achievements_for_a_user_who_has_earned_none()
    {
        const string sub = "sub-henry-3";
        await CreateProfileAsync(sub, "henry11");
        await Seeder.CreateAchievementDefinitionAsync("first-solve", "First Solve");

        UserProfileDto profile = await GetProfileAsync("henry11");

        Assert.NotNull(profile.Achievements);
        Assert.Empty(profile.Achievements!);
    }

    [Fact]
    public async Task GetProfile_omits_an_award_whose_definition_was_retired()
    {
        const string sub = "sub-henry-4";
        Guid userId = await CreateProfileAsync(sub, "henry12");
        Guid retiredId = await Seeder.CreateAchievementDefinitionAsync(
            "retired-one",
            "Retired One",
            isActive: false
        );
        await Seeder.AwardAchievementAsync(userId, retiredId);

        UserProfileDto profile = await GetProfileAsync("henry12");

        Assert.NotNull(profile.Achievements);
        Assert.Empty(profile.Achievements!);
    }

    private async Task<Guid> CreateProfileAsync(string sub, string username)
    {
        HttpRequestMessage request = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        request.Content = JsonContent.Create(new UpsertUserRequest(username, null, null));
        HttpResponseMessage response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await Seeder.GetUserIdBySubAsync(sub);
    }

    private async Task<UserProfileDto> GetProfileAsync(string username)
    {
        HttpResponseMessage response = await Client.GetAsync($"/api/v1/user/profile/{username}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        UserProfileDto? profile = await response.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions);
        Assert.NotNull(profile);

        return profile!;
    }
}