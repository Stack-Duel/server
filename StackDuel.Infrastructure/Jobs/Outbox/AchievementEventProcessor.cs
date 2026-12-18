using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StackDuel.Application.Events;
using StackDuel.Application.Messaging.Messages;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Achievements.Enums;
using StackDuel.Domain.Feedback.Enums;
using StackDuel.Domain.Games.Entities;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.Languages.Entities;
using StackDuel.Domain.Problems.Entities;
using StackDuel.Domain.Problems.Enums;
using StackDuel.Domain.Problems.ValueObjects;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Submissions.Enums;
using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Jobs.Outbox;

internal sealed partial class AchievementEventProcessor(
    StackDuelDbContext context,
    IAdvisoryLockService advisoryLockService,
    IDomainEventDispatcher domainEventDispatcher,
    ILogger<AchievementEventProcessor> logger
)
{
    private const short SupportedSchemaVersion = 1;

    public async Task ProcessAsync(OutboxEventMessage message, CancellationToken cancellationToken)
    {
        ValidateMessage(message);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await advisoryLockService.AcquireLockAsync("achievement-event-receipt", message.OutboxMessageId, cancellationToken);

        if (await context.AchievementEventReceipts.AnyAsync(
                receipt => receipt.OutboxMessageId == message.OutboxMessageId,
                cancellationToken
            ))
        {
            await transaction.CommitAsync(cancellationToken);
            LogDuplicateEvent(message.OutboxMessageId);
            return;
        }

        context.AchievementEventReceipts.Add(new AchievementEventReceipt(message.OutboxMessageId));
        await context.SaveChangesAsync(cancellationToken);

        List<Guid> userIds = await GetAffectedUsersAsync(message, cancellationToken);
        DateOnly todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        List<UserAchievement> awarded = [];

        foreach (Guid userId in userIds.Distinct().Order())
        {
            UserAchievementStats stats = await GetLockedStatsAsync(userId, cancellationToken);
            UserAchievementStats rebuiltStats = await BuildStatsAsync(userId, cancellationToken);
            rebuiltStats.ExpireSolveStreakNotActiveOn(todayUtc);
            stats.ReplaceCalculatedValuesFrom(rebuiltStats);
            awarded.AddRange(await AwardEligibleAchievementsAsync(userId, stats, cancellationToken));
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        LogProcessedEvent(message.EventTypeCode, message.OutboxMessageId, userIds.Count);

        await domainEventDispatcher.DispatchAsync(
            awarded.SelectMany(achievement => achievement.PopDomainEvents()),
            cancellationToken
        );
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Skipped already processed outbox event {OutboxMessageId}")]
    private partial void LogDuplicateEvent(Guid outboxMessageId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Processed achievement event {EventTypeCode} ({OutboxMessageId}) for {UserCount} user(s)"
    )]
    private partial void LogProcessedEvent(string eventTypeCode, Guid outboxMessageId, int userCount);

    private static void ValidateMessage(OutboxEventMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.OutboxMessageId == Guid.Empty)
            throw new InvalidOperationException("Outbox event message id must not be empty.");

        if (message.EventTypeId == Guid.Empty)
            throw new InvalidOperationException("Outbox event type id must not be empty.");

        if (message.AggregateId == Guid.Empty)
            throw new InvalidOperationException("Outbox event aggregate id must not be empty.");

        if (message.SchemaVersion != SupportedSchemaVersion)
            throw new InvalidOperationException(
                $"Unsupported outbox event schema version {message.SchemaVersion} for '{message.EventTypeCode}'."
            );

        if (message.Payload.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new InvalidOperationException("Outbox event payload must be a JSON object.");
    }

    private async Task<List<Guid>> GetAffectedUsersAsync(
        OutboxEventMessage message,
        CancellationToken cancellationToken
    )
    {
        switch (message.EventTypeCode)
        {
            case OutboxEventTypes.SubmissionAccepted:
                {
                    if (message.AggregateType != "Submission")
                        throw new InvalidOperationException("Accepted submission events must have a Submission aggregate.");

                    Guid? userId = await context.Submissions
                        .AsNoTracking()
                        .Where(submission =>
                            submission.Id == message.AggregateId
                            && submission.Status == SubmissionStatus.Accepted
                            && submission.Type == SubmissionType.Submit
                        )
                        .Select(submission => (Guid?)submission.UserId)
                        .SingleOrDefaultAsync(cancellationToken);

                    return SingleUserOrSkip(message, userId);
                }
            case OutboxEventTypes.GameCompleted:
                {
                    if (message.AggregateType != "Game")
                        throw new InvalidOperationException("Completed game events must have a Game aggregate.");

                    bool completed = await context.Games
                        .AsNoTracking()
                        .AnyAsync(
                            game => game.Id == message.AggregateId && game.Status == GameStatus.Completed,
                            cancellationToken
                        );

                    if (!completed)
                        return SkipIneligibleAggregate(message);

                    List<Guid> userIds = await context.GameParticipants
                        .AsNoTracking()
                        .Where(participant => participant.GameId == message.AggregateId)
                        .Select(participant => participant.UserId)
                        .ToListAsync(cancellationToken);

                    return userIds.Count > 0 ? userIds : SkipIneligibleAggregate(message);
                }
            case OutboxEventTypes.BugReported:
                {
                    if (message.AggregateType != "FeedbackSubmission")
                        throw new InvalidOperationException("Bug report events must have a FeedbackSubmission aggregate.");

                    Guid? userId = await context.FeedbackSubmissions
                        .AsNoTracking()
                        .Where(feedback => feedback.Id == message.AggregateId && feedback.Type == FeedbackType.Bug)
                        .Select(feedback => (Guid?)feedback.UserId)
                        .SingleOrDefaultAsync(cancellationToken);

                    return SingleUserOrSkip(message, userId);
                }
            default:
                throw new InvalidOperationException($"Unsupported achievement event type '{message.EventTypeCode}'.");
        }
    }

    private List<Guid> SingleUserOrSkip(OutboxEventMessage message, Guid? userId) =>
        userId.HasValue ? [userId.Value] : SkipIneligibleAggregate(message);

    private List<Guid> SkipIneligibleAggregate(OutboxEventMessage message)
    {
        LogIneligibleAggregate(message.EventTypeCode, message.AggregateType, message.AggregateId);
        return [];
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Skipped achievement event {EventTypeCode}: {AggregateType} {AggregateId} was not found or is no longer eligible"
    )]
    private partial void LogIneligibleAggregate(string eventTypeCode, string aggregateType, Guid aggregateId);

    private async Task<UserAchievementStats> GetLockedStatsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await advisoryLockService.AcquireUserScopedLockAsync(userId, cancellationToken);

        UserAchievementStats? stats = await context.UserAchievementStats
            .SingleOrDefaultAsync(current => current.UserId == userId, cancellationToken);

        if (stats is null)
        {
            stats = new UserAchievementStats(userId);
            context.UserAchievementStats.Add(stats);
        }
        else
        {
            await context.Entry(stats).Collection(current => current.Languages).LoadAsync(cancellationToken);
        }

        return stats;
    }

    private async Task<UserAchievementStats> BuildStatsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rebuilt = new UserAchievementStats(userId);
        List<SolveRecord> solves = await (
            from submission in context.Submissions.AsNoTracking()
            join setup in context.Set<ProblemSetup>().AsNoTracking()
                on submission.ProblemSetupId equals setup.Id
            join versionSetup in context.Set<ProblemVersionSetup>().AsNoTracking()
                on new
                {
                    ProblemVersionId = submission.ProblemVersionId,
                    submission.ProblemSetupId,
                }
                equals new
                {
                    ProblemVersionId = (Guid?)EF.Property<Guid>(versionSetup, "problem_version_id"),
                    versionSetup.ProblemSetupId,
                }
                into versionSetups
            from versionSetup in versionSetups.DefaultIfEmpty()
            join languageVersion in context.Set<LanguageVersionEntry>().IgnoreQueryFilters().AsNoTracking()
                on (versionSetup == null ? setup.LanguageVersionId : versionSetup.LanguageVersionId) equals languageVersion.Id
            join problem in context.Problems.IgnoreQueryFilters().AsNoTracking()
                on EF.Property<Guid>(setup, "problem_id") equals problem.Id
            join version in context.Set<ProblemVersion>().AsNoTracking()
                on submission.ProblemVersionId equals (Guid?)version.Id into versions
            from version in versions.DefaultIfEmpty()
            where submission.UserId == userId
                && submission.Status == SubmissionStatus.Accepted
                && submission.Type == SubmissionType.Submit
            select new SolveRecord(
                submission.CreatedAt,
                EF.Property<Guid>(languageVersion, "language_id"),
                version == null ? problem.Difficulty.Value : version.Difficulty.Value
            )
        ).ToListAsync(cancellationToken);

        foreach (SolveRecord solve in solves.OrderBy(item => item.CreatedAt))
        {
            DateOnly solvedOnUtc = DateOnly.FromDateTime(DateTime.SpecifyKind(solve.CreatedAt, DateTimeKind.Utc));
            rebuilt.RecordAcceptedSolve(new Difficulty(solve.Difficulty).Tier, solvedOnUtc);
            rebuilt.RecordLanguageUsed(solve.LanguageId);
        }

        List<CompletedGameRecord> games = await (
            from game in context.Games.AsNoTracking()
            join mode in context.GameModes.AsNoTracking() on game.GameModeId equals mode.Id
            join participant in context.GameParticipants.AsNoTracking() on game.Id equals participant.GameId
            where game.Status == GameStatus.Completed && participant.UserId == userId
            select new CompletedGameRecord(
                game.Id,
                game.EndedAt,
                mode.MaxPlayers,
                participant.Score
            )
        ).ToListAsync(cancellationToken);

        Guid[] gameIds = [.. games.Select(game => game.GameId)];
        Dictionary<Guid, int[]> scoresByGame = gameIds.Length == 0
            ? []
            : (await context.GameParticipants
                .AsNoTracking()
                .Where(participant => gameIds.Contains(participant.GameId))
                .Select(participant => new { participant.GameId, participant.Score })
                .ToListAsync(cancellationToken))
                .GroupBy(participant => participant.GameId)
                .ToDictionary(group => group.Key, group => group.Select(participant => participant.Score).ToArray());

        foreach (CompletedGameRecord game in games.OrderBy(item => item.EndedAt).ThenBy(item => item.GameId))
        {
            if (game.EndedAt is null)
                throw new InvalidOperationException($"Completed game {game.GameId} has no end time.");

            int[] scores = scoresByGame[game.GameId];
            int maximumScore = scores.Max();
            int topScorerCount = scores.Count(score => score == maximumScore);
            GameOutcome outcome = game.MaxPlayers <= 1
                ? GameOutcome.Solo
                : game.Score < maximumScore
                    ? GameOutcome.Lost
                    : topScorerCount > 1
                        ? GameOutcome.Drawn
                        : GameOutcome.Won;

            rebuilt.RecordGameResult(outcome);
        }

        int bugReportCount = await context.FeedbackSubmissions
            .AsNoTracking()
            .CountAsync(feedback => feedback.UserId == userId && feedback.Type == FeedbackType.Bug, cancellationToken);

        for (int i = 0; i < bugReportCount; i++)
            rebuilt.RecordBugReport();

        return rebuilt;
    }

    private async Task<IReadOnlyList<UserAchievement>> AwardEligibleAchievementsAsync(
        Guid userId,
        UserAchievementStats stats,
        CancellationToken cancellationToken
    )
    {
        var eligibleDefinitions = await context.AchievementDefinitions
            .AsNoTracking()
            .Where(definition =>
                definition.IsActive
                && definition.CriteriaType == AchievementCriteriaType.Threshold
                && definition.CriteriaStat != null
                && definition.CriteriaThreshold != null
            )
            .ToListAsync(cancellationToken);

        var alreadyEarned = await context.UserAchievements
            .AsNoTracking()
            .Where(achievement => achievement.UserId == userId)
            .Select(achievement => achievement.AchievementDefinitionId)
            .ToHashSetAsync(cancellationToken);

        List<UserAchievement> awarded = [];

        foreach (AchievementDefinition definition in eligibleDefinitions)
        {
            AchievementStat stat = definition.CriteriaStat!.Value;
            if (alreadyEarned.Contains(definition.Id) || !definition.IsSatisfiedByThreshold(stats.GetStatValue(stat)))
                continue;

            UserAchievement achievement = new(userId, definition.Id);
            context.UserAchievements.Add(achievement);
            awarded.Add(achievement);
        }

        return awarded;
    }

    private sealed record SolveRecord(DateTime CreatedAt, Guid LanguageId, int Difficulty);

    private sealed record CompletedGameRecord(Guid GameId, DateTime? EndedAt, int MaxPlayers, int Score);
}