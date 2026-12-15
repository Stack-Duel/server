using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using StackDuel.Domain.Achievements.Entities;
using StackDuel.Domain.Audit.Entities;
using StackDuel.Domain.Authorization.Rbac.Entities;
using StackDuel.Domain.Authorization.Security.Entities;
using StackDuel.Domain.Campaigns.Entities;
using StackDuel.Domain.DailyChallenges.Entities;
using StackDuel.Domain.ExecutionAssets.Entities;
using StackDuel.Domain.ExecutionPipelines;
using StackDuel.Domain.FeatureFlags.Entities;
using StackDuel.Domain.Feedback.Entities;
using StackDuel.Domain.Games.Entities;
using StackDuel.Domain.Languages.Entities;
using StackDuel.Domain.Languages.Enums;
using StackDuel.Domain.Problems.Entities;
using StackDuel.Domain.Problems.Enums;
using StackDuel.Domain.Problems.RequiredLanguages.Entities;
using StackDuel.Domain.ProblemValidation.Entities;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.SubmissionJobs;
using StackDuel.Domain.Submissions.Entities;
using StackDuel.Domain.TestCaseGeneration.Entities;
using StackDuel.Domain.TestSuites.Entities;
using StackDuel.Domain.Tracks.Entities;
using StackDuel.Domain.Users.Entities;
using StackDuel.Infrastructure.ExecutionEngine.Assert;
using StackDuel.Infrastructure.ExecutionEngine.Judge0;

namespace StackDuel.Infrastructure.Persistence;

internal sealed class StackDuelDbContext(DbContextOptions<StackDuelDbContext> options) : DbContext(options)
{
    private const string OutboxEventAggregateConstraintName = "AK_outbox_messages_event_aggregate";

    public DbSet<AdditionalFileBundle> AdditionalFileBundles { get; init; }

    public DbSet<AchievementDefinition> AchievementDefinitions { get; init; }

    public DbSet<UserAchievement> UserAchievements { get; init; }

    public DbSet<UserAchievementStats> UserAchievementStats { get; init; }

    public DbSet<UserAchievementStatLanguage> UserAchievementStatLanguages { get; init; }

    public DbSet<AchievementEventReceipt> AchievementEventReceipts { get; init; }

    public DbSet<OutboxMessage> OutboxMessages { get; init; }

    public DbSet<OutboxEventType> OutboxEventTypes { get; init; }

    public DbSet<Campaign> Campaigns { get; init; }

    public DbSet<CampaignModule> CampaignModules { get; init; }

    public DbSet<CampaignUnit> CampaignUnits { get; init; }

    public DbSet<UnitProblem> UnitProblems { get; init; }

    public DbSet<CampaignPrerequisite> CampaignPrerequisites { get; init; }

    public DbSet<CampaignEnrollment> CampaignEnrollments { get; init; }

    public DbSet<UnitCompletion> UnitCompletions { get; init; }

    public DbSet<DailyChallenge> DailyChallenges { get; init; }

    public DbSet<AuditLogEntry> AuditLogEntries { get; init; }

    public DbSet<ExecutionPipeline> ExecutionPipelines { get; init; }

    public DbSet<FeedbackSubmission> FeedbackSubmissions { get; init; }

    public DbSet<FeatureFlag> FeatureFlags { get; init; }

    public DbSet<FeatureFlagUserOverride> FeatureFlagUserOverrides { get; init; }

    public DbSet<FeatureFlagGroupOverride> FeatureFlagGroupOverrides { get; init; }

    public DbSet<Group> Groups { get; init; }

    public DbSet<Game> Games { get; init; }

    public DbSet<GameMode> GameModes { get; init; }

    public DbSet<GameModeTimeOption> GameModeTimeOptions { get; init; }

    public DbSet<GameParticipant> GameParticipants { get; init; }

    public DbSet<GameRound> GameRounds { get; init; }

    public DbSet<GameRoundResult> GameRoundResults { get; init; }

    public DbSet<GameRoundSolution> GameRoundSolutions { get; init; }

    public DbSet<GameRoundSubmission> GameRoundSubmissions { get; init; }

    public DbSet<GameTrack> GameTracks { get; init; }

    public DbSet<Leaderboard> Leaderboards { get; init; }

    public DbSet<LeaderboardParticipant> LeaderboardParticipants { get; init; }

    public DbSet<Language> Languages { get; init; }

    public DbSet<Permission> Permissions { get; init; }

    public DbSet<Problem> Problems { get; init; }

    public DbSet<ProblemPool> ProblemPools { get; init; }

    public DbSet<ProblemReaction> ProblemReactions { get; init; }

    public DbSet<ProblemReactionType> ProblemReactionTypes { get; init; }

    public DbSet<ProblemTag> Tags { get; init; }

    public DbSet<RequiredProblemLanguage> RequiredProblemLanguages { get; init; }

    public DbSet<ProblemValidationJob> ProblemValidationJobs { get; init; }

    public DbSet<Role> Roles { get; init; }

    public DbSet<RolePermission> RolePermissions { get; init; }

    public DbSet<SecurityRestriction> SecurityRestrictions { get; init; }

    public DbSet<Submission> Submissions { get; init; }

    public DbSet<SubmissionJob> SubmissionJobs { get; init; }

    public DbSet<TestCaseGenerationSpec> TestCaseGenerationSpecs { get; init; }

    public DbSet<TestCaseGenerationJob> TestCaseGenerationJobs { get; init; }

    public DbSet<TestSuite> TestSuites { get; init; }

    public DbSet<Track> Tracks { get; init; }

    public DbSet<User> Users { get; init; }

    public DbSet<UserAvatar> UserAvatars { get; init; }

    public DbSet<Judge0StepConfiguration> Judge0StepConfigurations { get; init; }
    public DbSet<AssertStepConfiguration> AssertStepConfigurations { get; init; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AddStatsOutboxMessages();

        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException exception) when (IsOutboxDuplicateKeyViolation(exception))
        {
            if (!DiscardAlreadyPersistedOutboxMessages())
                throw;

            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        await AddStatsOutboxMessagesAsync(cancellationToken);

        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsOutboxDuplicateKeyViolation(exception))
        {
            if (!await DiscardAlreadyPersistedOutboxMessagesAsync(cancellationToken))
                throw;

            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(StackDuelDbContext).Assembly,
            t => t.Namespace is null || !t.Namespace.StartsWith("StackDuel.Infrastructure.Persistence.Read")
        );

        MarkDomainAssignedIdentifiersAsNotStoreGenerated(modelBuilder);

        modelBuilder
            .Entity<Problem>()
            .HasQueryFilter(problem => problem.Status == ProblemStatus.Published && problem.DeletedAt == null);
        modelBuilder.Entity<Language>().HasQueryFilter(language => language.Status == LanguageStatus.Active);
        modelBuilder
            .Entity<LanguageVersionEntry>()
            .HasQueryFilter(version => version.Status == LanguageVersionStatus.Active);
    }

    private List<OutboxMessageDraft> GetStatsOutboxMessages() => ChangeTracker
        .Entries<AggregateRoot>()
        .SelectMany(entry => entry.Entity.DomainEvents.Select(StatsOutboxMessageFactory.Create))
        .OfType<OutboxMessageDraft>()
        .ToList();

    private void AddStatsOutboxMessages()
    {
        List<OutboxMessageDraft> drafts = GetStatsOutboxMessages();
        if (drafts.Count == 0)
            return;

        IReadOnlyDictionary<string, Guid> eventTypeIds = ResolveEventTypeIds(drafts);
        List<OutboxMessage> candidates = [.. drafts.Select(draft => ToOutboxMessage(draft, eventTypeIds))];
        HashSet<OutboxEventAggregateKey> existing = GetExistingOutboxKeys(candidates);
        foreach (OutboxMessage candidate in candidates)
        {
            var key = new OutboxEventAggregateKey(
                candidate.EventTypeId,
                candidate.AggregateType,
                candidate.AggregateId
            );
            if (existing.Add(key))
                OutboxMessages.Add(candidate);
        }
    }

    private async Task AddStatsOutboxMessagesAsync(CancellationToken cancellationToken)
    {
        List<OutboxMessageDraft> drafts = GetStatsOutboxMessages();
        if (drafts.Count == 0)
            return;

        IReadOnlyDictionary<string, Guid> eventTypeIds = await ResolveEventTypeIdsAsync(drafts, cancellationToken);
        List<OutboxMessage> candidates = [.. drafts.Select(draft => ToOutboxMessage(draft, eventTypeIds))];
        HashSet<OutboxEventAggregateKey> existing = await GetExistingOutboxKeysAsync(candidates, cancellationToken);
        foreach (OutboxMessage candidate in candidates)
        {
            var key = new OutboxEventAggregateKey(
                candidate.EventTypeId,
                candidate.AggregateType,
                candidate.AggregateId
            );
            if (existing.Add(key))
                OutboxMessages.Add(candidate);
        }
    }

    private IReadOnlyDictionary<string, Guid> ResolveEventTypeIds(IReadOnlyCollection<OutboxMessageDraft> drafts)
    {
        string[] codes = drafts.Select(draft => draft.EventTypeCode).Distinct().ToArray();
        Dictionary<string, Guid> ids = OutboxEventTypes
            .Where(eventType => codes.Contains(eventType.Code))
            .ToDictionary(eventType => eventType.Code, eventType => eventType.Id, StringComparer.Ordinal);
        EnsureEventTypesExist(codes, ids);
        return ids;
    }

    private async Task<IReadOnlyDictionary<string, Guid>> ResolveEventTypeIdsAsync(
        IReadOnlyCollection<OutboxMessageDraft> drafts,
        CancellationToken cancellationToken
    )
    {
        string[] codes = drafts.Select(draft => draft.EventTypeCode).Distinct().ToArray();
        Dictionary<string, Guid> ids = await OutboxEventTypes
            .Where(eventType => codes.Contains(eventType.Code))
            .ToDictionaryAsync(eventType => eventType.Code, eventType => eventType.Id, cancellationToken);
        EnsureEventTypesExist(codes, ids);
        return ids;
    }

    private static void EnsureEventTypesExist(string[] codes, IReadOnlyDictionary<string, Guid> ids)
    {
        string[] missing = codes.Where(code => !ids.ContainsKey(code)).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException(
                $"Outbox event type(s) are missing from public.event_types: {string.Join(", ", missing)}. Apply the schema scripts before accepting these events."
            );
    }

    private static OutboxMessage ToOutboxMessage(
        OutboxMessageDraft draft,
        IReadOnlyDictionary<string, Guid> eventTypeIds
    ) => new(
        eventTypeIds[draft.EventTypeCode],
        draft.AggregateType,
        draft.AggregateId,
        draft.Payload,
        draft.OccurredAt
    );

    private static HashSet<OutboxEventAggregateKey> KeysOf(IEnumerable<OutboxMessage> messages) =>
        [.. messages.Select(message => new OutboxEventAggregateKey(
            message.EventTypeId,
            message.AggregateType,
            message.AggregateId
        ))];

    private IQueryable<OutboxMessage> PersistedMessagesForAggregatesOf(IReadOnlyCollection<OutboxMessage> candidates)
    {
        Guid[] aggregateIds = [.. candidates.Select(message => message.AggregateId).Distinct()];

        return OutboxMessages.AsNoTracking().Where(message => aggregateIds.Contains(message.AggregateId));
    }

    private HashSet<OutboxEventAggregateKey> QueryPersistedOutboxKeys(IReadOnlyCollection<OutboxMessage> candidates)
    {
        HashSet<OutboxEventAggregateKey> candidateKeys = KeysOf(candidates);

        return
        [
            .. PersistedMessagesForAggregatesOf(candidates)
                .AsEnumerable()
                .Select(message => new OutboxEventAggregateKey(
                    message.EventTypeId,
                    message.AggregateType,
                    message.AggregateId
                ))
                .Where(candidateKeys.Contains),
        ];
    }

    private async Task<HashSet<OutboxEventAggregateKey>> QueryPersistedOutboxKeysAsync(
        IReadOnlyCollection<OutboxMessage> candidates,
        CancellationToken cancellationToken
    )
    {
        HashSet<OutboxEventAggregateKey> candidateKeys = KeysOf(candidates);
        List<OutboxMessage> persisted = await PersistedMessagesForAggregatesOf(candidates)
            .ToListAsync(cancellationToken);

        return
        [
            .. persisted
                .Select(message => new OutboxEventAggregateKey(
                    message.EventTypeId,
                    message.AggregateType,
                    message.AggregateId
                ))
                .Where(candidateKeys.Contains),
        ];
    }

    private HashSet<OutboxEventAggregateKey> GetExistingOutboxKeys(IReadOnlyCollection<OutboxMessage> candidates)
    {
        HashSet<OutboxEventAggregateKey> existing = QueryPersistedOutboxKeys(candidates);
        existing.UnionWith(KeysOf(OutboxMessages.Local).Intersect(KeysOf(candidates)));

        return existing;
    }

    private async Task<HashSet<OutboxEventAggregateKey>> GetExistingOutboxKeysAsync(
        IReadOnlyCollection<OutboxMessage> candidates,
        CancellationToken cancellationToken
    )
    {
        HashSet<OutboxEventAggregateKey> existing = await QueryPersistedOutboxKeysAsync(candidates, cancellationToken);
        existing.UnionWith(KeysOf(OutboxMessages.Local).Intersect(KeysOf(candidates)));

        return existing;
    }

    private static bool IsOutboxDuplicateKeyViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgresException
        && postgresException.ConstraintName == OutboxEventAggregateConstraintName;

    private bool DiscardAlreadyPersistedOutboxMessages()
    {
        OutboxMessage[] pending = GetPendingOutboxMessages();
        if (pending.Length == 0)
            return false;

        return DetachPersisted(pending, QueryPersistedOutboxKeys(pending));
    }

    private async Task<bool> DiscardAlreadyPersistedOutboxMessagesAsync(CancellationToken cancellationToken)
    {
        OutboxMessage[] pending = GetPendingOutboxMessages();
        if (pending.Length == 0)
            return false;

        return DetachPersisted(pending, await QueryPersistedOutboxKeysAsync(pending, cancellationToken));
    }

    private OutboxMessage[] GetPendingOutboxMessages() =>
        [.. OutboxMessages.Local.Where(message => Entry(message).State == EntityState.Added)];

    private bool DetachPersisted(
        IReadOnlyCollection<OutboxMessage> pending,
        IReadOnlySet<OutboxEventAggregateKey> persistedKeys
    )
    {
        int detachedCount = 0;

        foreach (OutboxMessage message in pending)
        {
            if (
                !persistedKeys.Contains(
                    new OutboxEventAggregateKey(message.EventTypeId, message.AggregateType, message.AggregateId)
                )
            )
                continue;

            Entry(message).State = EntityState.Detached;
            detachedCount++;
        }

        return detachedCount > 0;
    }

    private static void MarkDomainAssignedIdentifiersAsNotStoreGenerated(ModelBuilder modelBuilder)
    {
        IEnumerable<IMutableProperty> domainAssignedKeyProperties = modelBuilder
            .Model.GetEntityTypes()
            .Where(entityType => typeof(Entity).IsAssignableFrom(entityType.ClrType))
            .Select(entityType => entityType.FindPrimaryKey())
            .Where(primaryKey => primaryKey is not null)
            .SelectMany(primaryKey => primaryKey!.Properties)
            .Where(property => property.ClrType == typeof(Guid));

        foreach (IMutableProperty property in domainAssignedKeyProperties)
        {
            property.ValueGenerated = ValueGenerated.Never;
        }
    }
}
internal readonly record struct OutboxEventAggregateKey(Guid EventTypeId, string AggregateType, Guid AggregateId);