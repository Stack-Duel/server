using StackDuel.Application.Configuration;
using StackDuel.Application.ExecutionEngine;
using StackDuel.Infrastructure.ExecutionEngine.Judge0;
using System.Net;
using System.Text;
using System.Text.Json;

namespace StackDuel.Infrastructure.Tests.ExecutionEngine;

public class Judge0ExecutionEngineStrategyTests
{
    private sealed class StubHandler(string responseBody) : HttpMessageHandler
    {
        public string? CapturedRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.Content is not null)
                CapturedRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static (Judge0ExecutionEngineStrategy Strategy, StubHandler Handler) Build(
        string responseBody,
        Judge0Options? options = null
    )
    {
        var handler = new StubHandler(responseBody);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://judge0.test/") };

        return (new Judge0ExecutionEngineStrategy(http, options ?? new Judge0Options { IsEncoded = false }), handler);
    }

    private static string PollResponseWithStdout(string stdout) =>
        JsonSerializer.Serialize(
            new
            {
                submissions = new[]
                {
                    new
                    {
                        token = "token-1",
                        stdout,
                        stderr = (string?)null,
                        compile_output = (string?)null,
                        time = (double?)0.1,
                        memory = (int?)1024,
                        status = new { id = 3, description = "Accepted" },
                    },
                },
            }
        );

    [Fact]
    public async Task SubmitBatchAsync_SendsWallTimeAndOutputSizeLimits()
    {
        var options = new Judge0Options
        {
            IsEncoded = false,
            WallTimeLimitInSeconds = 12,
            MaxOutputSizeKb = 64,
        };

        (Judge0ExecutionEngineStrategy strategy, StubHandler handler) = Build("[{\"token\":\"token-1\"}]", options);

        await strategy.SubmitBatchAsync(
            [new ExecutionEngineSubmission("code", 63, null, TimeLimitMs: 5000, MemoryLimitKb: 128000)]
        );

        Assert.NotNull(handler.CapturedRequestBody);
        Assert.Contains("\"wall_time_limit\":12", handler.CapturedRequestBody);
        Assert.Contains("\"max_file_size\":64", handler.CapturedRequestBody);
    }

    [Fact]
    public async Task PollBatchAsync_OutputWithinLimit_IsReturnedUnchanged()
    {
        const string stdout = "all good";
        (Judge0ExecutionEngineStrategy strategy, _) = Build(PollResponseWithStdout(stdout));

        IReadOnlyList<ExecutionEngineResult> results = await strategy.PollBatchAsync(["token-1"]);

        Assert.Equal(stdout, Assert.Single(results).Stdout);
    }

    [Fact]
    public async Task PollBatchAsync_OutputOverLimit_IsTruncatedAndAnnotated()
    {
        var options = new Judge0Options { IsEncoded = false, MaxOutputSizeKb = 1 };
        string stdout = new('x', 4096);

        (Judge0ExecutionEngineStrategy strategy, _) = Build(PollResponseWithStdout(stdout), options);

        IReadOnlyList<ExecutionEngineResult> results = await strategy.PollBatchAsync(["token-1"]);

        string? returned = Assert.Single(results).Stdout;

        Assert.NotNull(returned);
        Assert.StartsWith(new string('x', 1024), returned);
        Assert.Contains("output truncated at 1 KB", returned);
        Assert.True(returned.Length < stdout.Length);
    }

    [Fact]
    public async Task PollBatchAsync_Base64OutputOverLimit_IsCappedBeforeDecodingAndStaysReadable()
    {
        var options = new Judge0Options { IsEncoded = true, MaxOutputSizeKb = 1 };
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('x', 2_000_000)));

        (Judge0ExecutionEngineStrategy strategy, _) = Build(PollResponseWithStdout(encoded), options);

        IReadOnlyList<ExecutionEngineResult> results = await strategy.PollBatchAsync(["token-1"]);

        string? returned = Assert.Single(results).Stdout;

        Assert.NotNull(returned);
        Assert.StartsWith("xxxx", returned);
        Assert.Contains("output truncated at 1 KB", returned);
        Assert.True(returned.Length < 2048);
    }
}