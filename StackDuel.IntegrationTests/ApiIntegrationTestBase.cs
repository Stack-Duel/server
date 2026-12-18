using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using StackDuel.IntegrationTests.Infrastructure;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public abstract class ApiIntegrationTestBase(IntegrationTestEnvironment environment) : IAsyncLifetime
{
    private HttpClient? _client;

    protected HttpClient Client => _client ?? throw new InvalidOperationException("InitializeAsync has not run yet.");

    protected TestDataSeeder Seeder
    {
        get => field ?? throw new InvalidOperationException("InitializeAsync has not run yet.");
        private set;
    }

    public Task InitializeAsync()
    {
        _client = environment.Factory.CreateClient();
        Seeder = new TestDataSeeder(environment.ConnectionString);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _client = null;

        await DatabaseReset.TruncateEverythingAsync(environment.ConnectionString);
        ClearProcessWideCaches();
    }

    /// <summary>
    /// The API host is shared by the whole collection, so its singleton <see cref="IMemoryCache"/>
    /// survives the truncate above. Without this, a sub reused by a later test resolves to the
    /// previous test's user id for the length of the cache window and reads come back empty.
    /// </summary>
    private void ClearProcessWideCaches()
    {
        if (environment.Factory.Services.GetService<IMemoryCache>() is MemoryCache memoryCache)
            memoryCache.Clear();
    }

    protected static HttpRequestMessage AuthenticatedRequest(HttpMethod method, string requestUri, string sub)
    {
        HttpRequestMessage request = new(method, requestUri);
        request.Headers.Add(TestAuthHandler.SubHeaderName, sub);
        return request;
    }
}