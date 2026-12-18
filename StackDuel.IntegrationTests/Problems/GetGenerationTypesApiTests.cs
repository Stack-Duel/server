using StackDuel.Application.TestCaseGeneration.Dtos;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using System.Net;
using System.Net.Http.Json;

namespace StackDuel.IntegrationTests.Problems;

public sealed class GetGenerationTypesApiTests(IntegrationTestEnvironment environment)
    : ApiIntegrationTestBase(environment)
{
    private const string GenerationTypesUrl = "/api/v1/generation-type";

    private async Task<IReadOnlyList<GenerationTypeDto>> GetTypesAsync(string sub)
    {
        HttpResponseMessage response = await Client.SendAsync(
            AuthenticatedRequest(HttpMethod.Get, GenerationTypesUrl, sub)
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<List<GenerationTypeDto>>() ?? [];
    }

    [Fact]
    public async Task GetGenerationTypes_ReturnsEverySupportedValueType()
    {
        const string sub = "sub-generation-types";
        await CreateAccountAsync(sub, "gentypes1");

        IReadOnlyList<GenerationTypeDto> types = await GetTypesAsync(sub);

        Assert.Equal(
            [.. GenerationValueTypes.Supported.Order()],
            [.. types.Select(type => type.Name).Order()]
        );
    }

    [Fact]
    public async Task GetGenerationTypes_DescribesWhichConstraintsEachTypeAccepts()
    {
        const string sub = "sub-generation-type-constraints";
        await CreateAccountAsync(sub, "gentypes2");

        IReadOnlyList<GenerationTypeDto> types = await GetTypesAsync(sub);

        GenerationTypeDto integerArray = types.Single(type => type.Name == GenerationValueTypes.IntegerArray);

        Assert.Equal(
            [
                GenerationConstraintKinds.Distinct,
                GenerationConstraintKinds.Length,
                GenerationConstraintKinds.Range,
                GenerationConstraintKinds.Sorted,
            ],
            integerArray.AllowedConstraintKinds
        );
        Assert.Equal("sequence", integerArray.Kind);

        GenerationTypeDto boolean = types.Single(type => type.Name == GenerationValueTypes.Boolean);

        Assert.Empty(boolean.AllowedConstraintKinds);
        Assert.Equal("scalar", boolean.Kind);
    }

    [Fact]
    public async Task GetGenerationTypes_WithoutAuthentication_IsRejected()
    {
        HttpResponseMessage response = await Client.GetAsync(GenerationTypesUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task CreateAccountAsync(string sub, string username)
    {
        HttpRequestMessage request = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        request.Content = JsonContent.Create(new { Username = username });

        HttpResponseMessage response = await Client.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }
}