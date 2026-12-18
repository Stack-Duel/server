using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using StackDuel.Api.Requests.User;
using StackDuel.Application.Events;
using StackDuel.Application.Messaging.Messages;
using StackDuel.Domain.Achievements.Events;
using StackDuel.Domain.SeedWork;
using StackDuel.Infrastructure.Jobs.Outbox;
using StackDuel.Infrastructure.Persistence;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace StackDuel.IntegrationTests.Achievements;

public sealed class AchievementEventProcessorTests : ApiIntegrationTestBase
{
    private readonly IntegrationTestEnvironment _environment;

    public AchievementEventProcessorTests(IntegrationTestEnvironment environment)
        : base(environment) => _environment = environment;

    [Fact]
    public async Task ProcessAsync_ProcessesBugReportOnceAndAwardsSatisfiedThresholds()
    {
        Guid userId = await CreateTestUserAsync();
        Guid feedbackId = Guid.NewGuid();
        Guid firstAchievementId = Guid.NewGuid();
        Guid higherAchievementId = Guid.NewGuid();
        await SeedFeedbackAndAchievementsAsync(userId, feedbackId, firstAchievementId, higherAchievementId);

        using JsonDocument payload = JsonDocument.Parse("{}");
        var message = new OutboxEventMessage(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "bug.reported",
            1,
            "FeedbackSubmission",
            feedbackId,
            payload.RootElement.Clone(),
            DateTime.UtcNow
        );

        await Task.WhenAll(ProcessInNewScopeAsync(message), ProcessInNewScopeAsync(message));

        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT stats.bug_reports_submitted,
                   count(earned.id) FILTER (WHERE earned.achievement_definition_id = @firstAchievementId),
                   count(earned.id) FILTER (WHERE earned.achievement_definition_id = @higherAchievementId),
                   (SELECT count(*) FROM public.achievement_event_receipts WHERE outbox_message_id = @outboxMessageId)
            FROM public.user_stats AS stats
            LEFT JOIN public.user_achievements AS earned ON earned.user_id = stats.user_id
            WHERE stats.user_id = @userId
            GROUP BY stats.bug_reports_submitted
            """;
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("firstAchievementId", firstAchievementId);
        command.Parameters.AddWithValue("higherAchievementId", higherAchievementId);
        command.Parameters.AddWithValue("outboxMessageId", message.OutboxMessageId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal(1, reader.GetInt64(1));
        Assert.Equal(0, reader.GetInt64(2));
        Assert.Equal(1, reader.GetInt64(3));
    }

    [Fact]
    public async Task ProcessAsync_RebuildsAcceptedSolveStatsAndAwardsThresholds()
    {
        Guid userId = await CreateTestUserAsync();
        Guid languageVersionId = await Seeder.CreateLanguageVersionAsync("achievement-language", 9001);
        Guid pipelineId = await Seeder.EnsureExecutionPipelineAsync("achievement-test-pipeline");
        Guid problemId = Guid.NewGuid();
        Guid setupId = Guid.NewGuid();
        Guid achievementId = Guid.NewGuid();

        await using (NpgsqlConnection connection = new(_environment.ConnectionString))
        {
            await connection.OpenAsync();
            await using (NpgsqlCommand problemCommand = connection.CreateCommand())
            {
                problemCommand.CommandText = """
                    INSERT INTO public.problems
                        (id, slug, title, question, difficulty, time_limit, memory_limit, status, created_at)
                    VALUES (@problemId, @slug, 'Achievement problem', 'Solve it', 300, 1000, 128, 2, now())
                    """;
                problemCommand.Parameters.AddWithValue("problemId", problemId);
                problemCommand.Parameters.AddWithValue("slug", $"achievement-{Guid.NewGuid():N}");
                await problemCommand.ExecuteNonQueryAsync();
            }

            await using (NpgsqlCommand setupCommand = connection.CreateCommand())
            {
                setupCommand.CommandText = """
                    INSERT INTO public.problem_setups
                        (id, language_version_id, pipeline_id, initial_code, additional_files, problem_id)
                    VALUES (@setupId, @languageVersionId, @pipelineId, 'print(1)', '[]', @problemId)
                    """;
                setupCommand.Parameters.AddWithValue("setupId", setupId);
                setupCommand.Parameters.AddWithValue("languageVersionId", languageVersionId);
                setupCommand.Parameters.AddWithValue("pipelineId", pipelineId);
                setupCommand.Parameters.AddWithValue("problemId", problemId);
                await setupCommand.ExecuteNonQueryAsync();
            }

            await using NpgsqlCommand achievementCommand = connection.CreateCommand();
            achievementCommand.CommandText = """
                    INSERT INTO public.achievement_definitions
                        (id, code, name, description, category, tier, icon_key, is_secret, is_active,
                         criteria_type, criteria_stat, criteria_threshold, custom_rule_key, created_at)
                    VALUES (@achievementId, 'test-first-solve', 'First solve', 'Solve one problem', 0, 1,
                            'code', false, true, 0, 0, 1, null, now())
                    """;
            achievementCommand.Parameters.AddWithValue("achievementId", achievementId);
            await achievementCommand.ExecuteNonQueryAsync();
        }

        Guid actualSubmissionId = await Seeder.CreateSubmissionAsync(
            userId,
            setupId,
            StackDuel.Domain.Submissions.Enums.SubmissionStatus.Accepted
        );

        using JsonDocument payload = JsonDocument.Parse("{}");
        var message = new OutboxEventMessage(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "submission.accepted",
            1,
            "Submission",
            actualSubmissionId,
            payload.RootElement.Clone(),
            DateTime.UtcNow
        );
        await ProcessInNewScopeAsync(message);

        await using NpgsqlConnection statsConnection = new(_environment.ConnectionString);
        await statsConnection.OpenAsync();
        await using NpgsqlCommand statsCommand = statsConnection.CreateCommand();
        statsCommand.CommandText = """
            SELECT stats.accepted_solve_count,
                   stats.solved_difficulty_mask,
                   (SELECT count(*) FROM public.user_stat_languages WHERE user_stats_id = stats.id),
                   (SELECT count(*) FROM public.user_achievements
                    WHERE user_id = stats.user_id AND achievement_definition_id = @achievementId)
            FROM public.user_stats AS stats
            WHERE stats.user_id = @userId
            """;
        statsCommand.Parameters.AddWithValue("userId", userId);
        statsCommand.Parameters.AddWithValue("achievementId", achievementId);

        await using NpgsqlDataReader statsReader = await statsCommand.ExecuteReaderAsync();
        Assert.True(await statsReader.ReadAsync());
        Assert.Equal(1, statsReader.GetInt32(0));
        Assert.Equal(2, statsReader.GetInt32(1));
        Assert.Equal(1, statsReader.GetInt64(2));
        Assert.Equal(1, statsReader.GetInt64(3));
    }

    [Fact]
    public async Task ProcessAsync_RecordsCompletedGameAndAwardsFirstGameAchievement()
    {
        Guid userId = await CreateTestUserAsync();
        Guid poolId = await Seeder.CreateProblemPoolAsync($"achievement-pool-{Guid.NewGuid():N}");
        Guid modeId = await Seeder.CreateGameModeAsync(
            $"achievement-solo-{Guid.NewGuid():N}",
            "Achievement solo",
            1,
            1,
            poolId
        );
        Guid gameId = await Seeder.CreatePendingGameAsync(modeId, poolId, userId);
        Guid achievementId = Guid.NewGuid();

        await using (NpgsqlConnection connection = new(_environment.ConnectionString))
        {
            await connection.OpenAsync();
            await using (NpgsqlCommand gameCommand = connection.CreateCommand())
            {
                gameCommand.CommandText = "UPDATE public.games SET status = 2, ended_at = now() WHERE id = @gameId";
                gameCommand.Parameters.AddWithValue("gameId", gameId);
                await gameCommand.ExecuteNonQueryAsync();
            }

            await using NpgsqlCommand achievementCommand = connection.CreateCommand();
            achievementCommand.CommandText = """
                    INSERT INTO public.achievement_definitions
                        (id, code, name, description, category, tier, icon_key, is_secret, is_active,
                         criteria_type, criteria_stat, criteria_threshold, custom_rule_key, created_at)
                    VALUES (@achievementId, 'test-first-duel', 'First duel', 'Play one game', 2, 1,
                            'swords', false, true, 0, 4, 1, null, now())
                    """;
            achievementCommand.Parameters.AddWithValue("achievementId", achievementId);
            await achievementCommand.ExecuteNonQueryAsync();
        }

        using JsonDocument payload = JsonDocument.Parse("{}");
        var message = new OutboxEventMessage(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "game.completed",
            1,
            "Game",
            gameId,
            payload.RootElement.Clone(),
            DateTime.UtcNow
        );
        await ProcessInNewScopeAsync(message);

        await using NpgsqlConnection statsConnection = new(_environment.ConnectionString);
        await statsConnection.OpenAsync();
        await using NpgsqlCommand statsCommand = statsConnection.CreateCommand();
        statsCommand.CommandText = """
            SELECT stats.games_played,
                   stats.games_won,
                   (SELECT count(*) FROM public.user_achievements
                    WHERE user_id = stats.user_id AND achievement_definition_id = @achievementId)
            FROM public.user_stats AS stats
            WHERE stats.user_id = @userId
            """;
        statsCommand.Parameters.AddWithValue("userId", userId);
        statsCommand.Parameters.AddWithValue("achievementId", achievementId);

        await using NpgsqlDataReader statsReader = await statsCommand.ExecuteReaderAsync();
        Assert.True(await statsReader.ReadAsync());
        Assert.Equal(1, statsReader.GetInt32(0));
        Assert.Equal(0, statsReader.GetInt32(1));
        Assert.Equal(1, statsReader.GetInt64(2));
    }

    [Fact]
    public async Task ProcessAsync_AwardingAnAchievement_DispatchesTheUnlockedDomainEvent()
    {
        Guid userId = await CreateTestUserAsync();
        Guid feedbackId = Guid.NewGuid();
        Guid firstAchievementId = Guid.NewGuid();
        Guid higherAchievementId = Guid.NewGuid();
        await SeedFeedbackAndAchievementsAsync(userId, feedbackId, firstAchievementId, higherAchievementId);

        using JsonDocument payload = JsonDocument.Parse("{}");
        var message = new OutboxEventMessage(
            Guid.NewGuid(),
            Guid.NewGuid(),
            OutboxEventTypes.BugReported,
            1,
            "FeedbackSubmission",
            feedbackId,
            payload.RootElement.Clone(),
            DateTime.UtcNow
        );

        RecordingDomainEventDispatcher dispatcher = new();
        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            AchievementEventProcessor processor = new(
                scope.ServiceProvider.GetRequiredService<StackDuelDbContext>(),
                scope.ServiceProvider.GetRequiredService<IAdvisoryLockService>(),
                dispatcher,
                scope.ServiceProvider.GetRequiredService<ILogger<AchievementEventProcessor>>()
            );
            await processor.ProcessAsync(message, CancellationToken.None);
        }

        AchievementUnlockedDomainEvent unlocked = Assert.Single(
            dispatcher.Events.OfType<AchievementUnlockedDomainEvent>()
        );
        Assert.Equal(userId, unlocked.UserId);
        Assert.Equal(firstAchievementId, unlocked.AchievementDefinitionId);
    }

    [Fact]
    public async Task ProcessAsync_AggregateIsNoLongerEligible_AcksWithoutAwardingOrThrowing()
    {
        Guid userId = await CreateTestUserAsync();
        Guid missingFeedbackId = Guid.NewGuid();
        Guid outboxMessageId = Guid.NewGuid();

        using JsonDocument payload = JsonDocument.Parse("{}");
        var message = new OutboxEventMessage(
            outboxMessageId,
            Guid.NewGuid(),
            OutboxEventTypes.BugReported,
            1,
            "FeedbackSubmission",
            missingFeedbackId,
            payload.RootElement.Clone(),
            DateTime.UtcNow
        );

        await ProcessInNewScopeAsync(message);

        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT (SELECT count(*) FROM public.achievement_event_receipts WHERE outbox_message_id = @outboxMessageId),
                   (SELECT count(*) FROM public.user_achievements WHERE user_id = @userId)
            """;
        command.Parameters.AddWithValue("outboxMessageId", outboxMessageId);
        command.Parameters.AddWithValue("userId", userId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt64(0));
        Assert.Equal(0, reader.GetInt64(1));
    }

    private sealed class RecordingDomainEventDispatcher : IDomainEventDispatcher
    {
        public List<IDomainEvent> Events { get; } = [];

        public Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            Events.AddRange(domainEvents);
            return Task.CompletedTask;
        }
    }

    private async Task<Guid> CreateTestUserAsync()
    {
        string sub = $"sub-achievement-{Guid.NewGuid():N}";
        HttpRequestMessage createUser = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        createUser.Content = JsonContent.Create(new UpsertUserRequest($"ach{Guid.NewGuid():N}"[..20], null, null));
        HttpResponseMessage createResponse = await Client.SendAsync(createUser);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        return await Seeder.GetUserIdBySubAsync(sub);
    }

    private async Task ProcessInNewScopeAsync(OutboxEventMessage message)
    {
        using IServiceScope scope = _environment.Factory.Services.CreateScope();
        AchievementEventProcessor processor = scope.ServiceProvider.GetRequiredService<AchievementEventProcessor>();
        await processor.ProcessAsync(message, CancellationToken.None);
    }

    private async Task SeedFeedbackAndAchievementsAsync(
        Guid userId,
        Guid feedbackId,
        Guid firstAchievementId,
        Guid higherAchievementId
    )
    {
        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();

        await using (NpgsqlCommand command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO public.feedback_submissions
                    (id, user_id, type, message, context_type, status, created_at)
                VALUES (@feedbackId, @userId, 0, 'test bug report', 0, 0, now())
                """;
            command.Parameters.AddWithValue("feedbackId", feedbackId);
            command.Parameters.AddWithValue("userId", userId);
            await command.ExecuteNonQueryAsync();
        }

        await using (NpgsqlCommand command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO public.achievement_definitions
                    (id, code, name, description, category, tier, icon_key, is_secret, is_active,
                     criteria_type, criteria_stat, criteria_threshold, custom_rule_key, created_at)
                VALUES
                    (@firstId, 'test-bug-one', 'First bug', 'One report', 3, 1, 'bug', false, true, 0, 7, 1, null, now()),
                    (@higherId, 'test-bug-two', 'Second bug', 'Two reports', 3, 2, 'bug', false, true, 0, 7, 2, null, now())
                """;
            command.Parameters.AddWithValue("firstId", firstAchievementId);
            command.Parameters.AddWithValue("higherId", higherAchievementId);
            await command.ExecuteNonQueryAsync();
        }
    }
}