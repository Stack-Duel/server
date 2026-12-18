using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using StackDuel.Api.Requests.User;
using StackDuel.Application.Messaging;
using StackDuel.Application.Messaging.Messages;
using StackDuel.Application.Users.Dtos;
using StackDuel.Domain.Feedback.Entities;
using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Feedback.ValueObjects;
using StackDuel.Infrastructure.Jobs.Outbox;
using StackDuel.Infrastructure.Persistence;
using StackDuel.Infrastructure.Persistence.Repositories;
using System.Net;
using System.Net.Http.Json;

namespace StackDuel.IntegrationTests.Achievements;

public sealed class OutboxMessagePublisherTests : ApiIntegrationTestBase
{
    private readonly IntegrationTestEnvironment _environment;

    public OutboxMessagePublisherTests(IntegrationTestEnvironment environment)
        : base(environment) => _environment = environment;

    [Fact]
    public async Task AchievementOutboxFlow_UpdatesUserStatsAfterRelayAndProcessing()
    {
        string sub = $"sub-achievement-{Guid.NewGuid():N}";
        string username = $"ach{Guid.NewGuid():N}"[..20];
        HttpRequestMessage createUser = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        createUser.Content = JsonContent.Create(new UpsertUserRequest(username, null, null));
        HttpResponseMessage createResponse = await Client.SendAsync(createUser);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        Guid userId = await Seeder.GetUserIdBySubAsync(sub);

        Guid eventTypeId = Guid.NewGuid();
        Guid achievementDefinitionId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);
        await SeedBugReportAchievementAsync(achievementDefinitionId);

        FeedbackSubmission[] feedbacks =
        [
            new FeedbackSubmission(
                userId,
                FeedbackType.Bug,
                new FeedbackMessage("achievement flow test one"),
                null,
                FeedbackContextType.None,
                null,
                null,
                null
            ),
            new FeedbackSubmission(
                userId,
                FeedbackType.Bug,
                new FeedbackMessage("achievement flow test two"),
                null,
                FeedbackContextType.None,
                null,
                null,
                null
            ),
        ];
        Guid[] feedbackIds = [.. feedbacks.Select(feedback => feedback.Id)];
        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<StackDuelDbContext>();
            context.FeedbackSubmissions.AddRange(feedbacks);
            await context.SaveChangesAsync();
        }

        var publisher = new RecordingMessagePublisher();
        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            var service = new OutboxMessagePublisherService(
                scope.ServiceProvider.GetRequiredService<StackDuelDbContext>(),
                scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>(),
                publisher,
                scope.ServiceProvider.GetRequiredService<ILogger<OutboxMessagePublisherService>>()
            );
            await service.PublishAvailableAsync(CancellationToken.None);
        }

        OutboxEventMessage[] publishedMessages = [.. publisher.Messages.Cast<OutboxEventMessage>()];
        Assert.Equal(2, publishedMessages.Length);
        Assert.Equal(1, publisher.BatchCount);
        Assert.All(publishedMessages, message =>
        {
            Assert.Equal(eventTypeId, message.EventTypeId);
            Assert.Equal("bug.reported", message.EventTypeCode);
            Assert.Equal("FeedbackSubmission", message.AggregateType);
        });
        Assert.Equal(feedbackIds.Order(), publishedMessages.Select(message => message.AggregateId).Order());

        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            AchievementEventProcessor processor = scope.ServiceProvider.GetRequiredService<AchievementEventProcessor>();
            foreach (OutboxEventMessage message in publishedMessages)
                await processor.ProcessAsync(message, CancellationToken.None);
        }

        HttpRequestMessage statsRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/user/profile/{username}/stats",
            sub
        );
        HttpResponseMessage statsResponse = await Client.SendAsync(statsRequest);
        Assert.Equal(HttpStatusCode.OK, statsResponse.StatusCode);
        UserGameStatsDto? stats = await statsResponse.Content.ReadFromJsonAsync<UserGameStatsDto>();
        Assert.NotNull(stats?.Stats);
        Assert.Equal(2, stats!.Stats!.BugReportsSubmitted);

        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT count(*) FILTER (WHERE outbox.published_at IS NOT NULL),
                   count(*) FILTER (WHERE outbox.locked_by IS NULL),
                   sum(outbox.attempt_count),
                   (SELECT count(*) FROM public.achievement_event_receipts AS receipt
                    JOIN public.outbox_messages AS event ON event.id = receipt.outbox_message_id
                    WHERE event.event_type_id = @eventTypeId),
                   (SELECT count(*) FROM public.user_achievements
                    WHERE user_id = @userId AND achievement_definition_id = @achievementDefinitionId)
            FROM public.outbox_messages AS outbox
            WHERE outbox.event_type_id = @eventTypeId
            """;
        command.Parameters.AddWithValue("eventTypeId", eventTypeId);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("achievementDefinitionId", achievementDefinitionId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(2, reader.GetInt64(0));
        Assert.Equal(2, reader.GetInt64(1));
        Assert.Equal(2, reader.GetInt64(2));
        Assert.Equal(2, reader.GetInt64(3));
        Assert.Equal(1, reader.GetInt64(4));
    }

    [Fact]
    public async Task PublishAvailableAsync_ClaimLeaseExpiresDuringPublish_DoesNotFailTheJob()
    {
        Guid userId = await CreateUserAsync();
        Guid eventTypeId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);
        await AddBugReportAsync(userId, "lease expiry test");

        LeaseStealingMessagePublisher publisher = new(_environment.ConnectionString);
        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            var service = new OutboxMessagePublisherService(
                scope.ServiceProvider.GetRequiredService<StackDuelDbContext>(),
                scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>(),
                publisher,
                scope.ServiceProvider.GetRequiredService<ILogger<OutboxMessagePublisherService>>()
            );

            await service.PublishAvailableAsync(CancellationToken.None);
        }

        Assert.Single(publisher.Messages);

        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT count(*) FILTER (WHERE published_at IS NULL)
            FROM public.outbox_messages
            WHERE event_type_id = @eventTypeId
            """;
        command.Parameters.AddWithValue("eventTypeId", eventTypeId);

        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task SaveChangesAsync_OutboxRowAlreadyExistsForTheAggregate_DropsTheDuplicateAndCommitsTheRest()
    {
        Guid userId = await CreateUserAsync();
        Guid eventTypeId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);

        FeedbackSubmission feedback = await AddBugReportAsync(userId, "duplicate outbox test");
        FeedbackSubmission second = await AddBugReportAsync(userId, "second bug report");

        using (IServiceScope scope = _environment.Factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<StackDuelDbContext>();
            context.OutboxMessages.Add(
                new OutboxMessage(eventTypeId, "FeedbackSubmission", feedback.Id, new { }, DateTime.UtcNow)
            );
            context.FeedbackSubmissions.Add(
                new FeedbackSubmission(
                    userId,
                    FeedbackType.General,
                    new FeedbackMessage("saved alongside the duplicate"),
                    null,
                    FeedbackContextType.None,
                    null,
                    null,
                    null
                )
            );

            await context.SaveChangesAsync();
        }

        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT (SELECT count(*) FROM public.outbox_messages
                    WHERE event_type_id = @eventTypeId AND aggregate_id = @aggregateId),
                   (SELECT count(*) FROM public.feedback_submissions WHERE user_id = @userId)
            """;
        command.Parameters.AddWithValue("eventTypeId", eventTypeId);
        command.Parameters.AddWithValue("aggregateId", feedback.Id);
        command.Parameters.AddWithValue("userId", userId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt64(0));
        Assert.Equal(3, reader.GetInt64(1));
        Assert.NotEqual(Guid.Empty, second.Id);
    }

    [Fact]
    public async Task PublishAvailableAsync_PublishingFails_ReleasesTheBatchForRetryAndRecordsTheError()
    {
        Guid userId = await CreateUserAsync();
        Guid eventTypeId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);
        await AddBugReportAsync(userId, "publish failure test");

        ThrowingMessagePublisher publisher = new(new InvalidOperationException("broker is unreachable"));
        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PublishWithAsync(publisher)
        );

        Assert.Equal("broker is unreachable", thrown.Message);
        OutboxRow row = await ReadSingleOutboxRowAsync(eventTypeId);
        Assert.Null(row.PublishedAt);
        Assert.Null(row.LockedBy);
        Assert.Null(row.LockedUntil);
        Assert.Equal("broker is unreachable", row.LastError);
        Assert.True(row.AvailableAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task PublishAvailableAsync_TheFailureMessageIsLongerThanTheColumn_StoresATruncatedError()
    {
        Guid userId = await CreateUserAsync();
        Guid eventTypeId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);
        await AddBugReportAsync(userId, "long error test");

        string hugeMessage = new('x', 5000);
        ThrowingMessagePublisher publisher = new(new InvalidOperationException(hugeMessage));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PublishWithAsync(publisher));

        OutboxRow row = await ReadSingleOutboxRowAsync(eventTypeId);
        Assert.Equal(4000, row.LastError?.Length);
    }

    [Fact]
    public async Task PublishAvailableAsync_AlreadyCancelled_ClaimsNothingAndThrows()
    {
        Guid userId = await CreateUserAsync();
        Guid eventTypeId = Guid.NewGuid();
        await SeedBugReportedEventTypeAsync(eventTypeId);
        await AddBugReportAsync(userId, "cancelled before claiming");

        RecordingMessagePublisher publisher = new();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => PublishWithAsync(publisher, cancellation.Token)
        );

        Assert.Empty(publisher.Messages);
        OutboxRow row = await ReadSingleOutboxRowAsync(eventTypeId);
        Assert.Null(row.PublishedAt);
        Assert.Null(row.LockedBy);
    }

    private async Task PublishWithAsync(IMessagePublisher publisher, CancellationToken cancellationToken = default)
    {
        using IServiceScope scope = _environment.Factory.Services.CreateScope();
        OutboxMessagePublisherService service = new(
            scope.ServiceProvider.GetRequiredService<StackDuelDbContext>(),
            scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>(),
            publisher,
            scope.ServiceProvider.GetRequiredService<ILogger<OutboxMessagePublisherService>>()
        );

        await service.PublishAvailableAsync(cancellationToken);
    }

    private sealed record OutboxRow(
        DateTime? PublishedAt,
        string? LockedBy,
        DateTime? LockedUntil,
        DateTime AvailableAt,
        string? LastError
    );

    private async Task<OutboxRow> ReadSingleOutboxRowAsync(Guid eventTypeId)
    {
        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT published_at, locked_by, locked_until, available_at, last_error
            FROM public.outbox_messages
            WHERE event_type_id = @eventTypeId
            """;
        command.Parameters.AddWithValue("eventTypeId", eventTypeId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        OutboxRow row = new(
            await reader.IsDBNullAsync(0) ? null : reader.GetDateTime(0),
            await reader.IsDBNullAsync(1) ? null : reader.GetString(1),
            await reader.IsDBNullAsync(2) ? null : reader.GetDateTime(2),
            reader.GetDateTime(3),
            await reader.IsDBNullAsync(4) ? null : reader.GetString(4)
        );
        Assert.False(await reader.ReadAsync());

        return row;
    }

    private sealed class ThrowingMessagePublisher(Exception failure) : IMessagePublisher
    {
        public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
            where T : class, IMessage => Task.CompletedTask;

        public Task PublishBatchAsync<T>(IReadOnlyCollection<T> messages, CancellationToken cancellationToken = default)
            where T : class, IMessage => Task.FromException(failure);

        public Task<long> PublishScheduledAsync<T>(
            T message,
            DateTimeOffset scheduledEnqueueTimeUtc,
            CancellationToken cancellationToken = default
        )
            where T : class, IMessage => Task.FromResult(0L);

        public Task CancelScheduledAsync<T>(long sequenceNumber, CancellationToken cancellationToken = default)
            where T : class, IMessage => Task.CompletedTask;
    }

    private async Task<Guid> CreateUserAsync()
    {
        string sub = $"sub-achievement-{Guid.NewGuid():N}";
        HttpRequestMessage createUser = AuthenticatedRequest(HttpMethod.Put, "/api/v1/user", sub);
        createUser.Content = JsonContent.Create(
            new UpsertUserRequest($"ach{Guid.NewGuid():N}"[..20], null, null)
        );
        HttpResponseMessage createResponse = await Client.SendAsync(createUser);
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        return await Seeder.GetUserIdBySubAsync(sub);
    }

    private async Task<FeedbackSubmission> AddBugReportAsync(Guid userId, string message)
    {
        FeedbackSubmission feedback = new(
            userId,
            FeedbackType.Bug,
            new FeedbackMessage(message),
            null,
            FeedbackContextType.None,
            null,
            null,
            null
        );

        using IServiceScope scope = _environment.Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<StackDuelDbContext>();
        context.FeedbackSubmissions.Add(feedback);
        await context.SaveChangesAsync();

        return feedback;
    }

    private sealed class LeaseStealingMessagePublisher(string connectionString) : IMessagePublisher
    {
        public List<object> Messages { get; } = [];

        public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
            where T : class, IMessage
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public async Task PublishBatchAsync<T>(
            IReadOnlyCollection<T> messages,
            CancellationToken cancellationToken = default
        )
            where T : class, IMessage
        {
            Messages.AddRange(messages);
            await StealTheLeaseAsync(cancellationToken);
        }

        public Task<long> PublishScheduledAsync<T>(
            T message,
            DateTimeOffset scheduledEnqueueTimeUtc,
            CancellationToken cancellationToken = default
        )
            where T : class, IMessage => Task.FromResult(0L);

        public Task CancelScheduledAsync<T>(long sequenceNumber, CancellationToken cancellationToken = default)
            where T : class, IMessage => Task.CompletedTask;

        private async Task StealTheLeaseAsync(CancellationToken cancellationToken)
        {
            await using NpgsqlConnection connection = new(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using NpgsqlCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE public.outbox_messages
                SET locked_by = 'another-instance', locked_until = now() + interval '5 minutes'
                WHERE published_at IS NULL AND locked_by IS NOT NULL
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private async Task SeedBugReportedEventTypeAsync(Guid eventTypeId)
    {
        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO public.event_types (id, code, description)
            VALUES (@eventTypeId, 'bug.reported', 'A user submitted a bug report.')
            """;
        command.Parameters.AddWithValue("eventTypeId", eventTypeId);
        await command.ExecuteNonQueryAsync();
    }

    private async Task SeedBugReportAchievementAsync(Guid achievementDefinitionId)
    {
        await using NpgsqlConnection connection = new(_environment.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO public.achievement_definitions
                (id, code, name, description, category, tier, icon_key, is_secret, is_active,
                 criteria_type, criteria_stat, criteria_threshold, custom_rule_key, created_at)
            VALUES (@id, 'test-two-bugs', 'Bug reporter', 'Report two bugs', 3, 1, 'bug', false, true,
                    0, 7, 2, null, now())
            """;
        command.Parameters.AddWithValue("id", achievementDefinitionId);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class RecordingMessagePublisher : IMessagePublisher
    {
        public List<object> Messages { get; } = [];

        public int BatchCount { get; private set; }

        public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
            where T : class, IMessage
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task PublishBatchAsync<T>(IReadOnlyCollection<T> messages, CancellationToken cancellationToken = default)
            where T : class, IMessage
        {
            BatchCount++;
            Messages.AddRange(messages);
            return Task.CompletedTask;
        }

        public Task<long> PublishScheduledAsync<T>(
            T message,
            DateTimeOffset scheduledEnqueueTimeUtc,
            CancellationToken cancellationToken = default
        )
            where T : class, IMessage => Task.FromResult(0L);

        public Task CancelScheduledAsync<T>(long sequenceNumber, CancellationToken cancellationToken = default)
            where T : class, IMessage => Task.CompletedTask;
    }
}