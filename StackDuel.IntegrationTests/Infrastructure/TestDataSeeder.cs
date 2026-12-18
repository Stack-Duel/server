using Npgsql;
using StackDuel.Domain.Achievements.Enums;
using StackDuel.Domain.Authorization.Rbac.Enums;
using StackDuel.Domain.Submissions.Enums;

namespace StackDuel.IntegrationTests.Infrastructure;

public sealed class TestDataSeeder(string connectionString)
{
    public async Task<Guid> GetUserIdBySubAsync(string sub, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM users WHERE sub = @sub";
        command.Parameters.AddWithValue("sub", sub);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result is Guid id ? id : throw new InvalidOperationException($"No user found with sub '{sub}'.");
    }

    public async Task<Guid> CreatePermissionAsync(
        string code,
        string description = "test permission",
        CancellationToken cancellationToken = default
    )
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO permissions (id, code, description) VALUES (@id, @code, @description)",
            cancellationToken,
            ("id", id),
            ("code", code),
            ("description", description)
        );
        return id;
    }

    public async Task<Guid> CreateRoleAsync(string name, CancellationToken cancellationToken = default)
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO roles (id, name) VALUES (@id, @name)",
            cancellationToken,
            ("id", id),
            ("name", name)
        );
        return id;
    }

    public Task GrantRolePermissionAsync(
        Guid roleId,
        Guid permissionId,
        DecisionEffect effect,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(
            "INSERT INTO role_permissions (role_id, permission_id, effect) VALUES (@roleId, @permissionId, @effect)",
            cancellationToken,
            ("roleId", roleId),
            ("permissionId", permissionId),
            ("effect", effect.ToString())
        );

    public async Task<Guid> CreateGroupAsync(string name, CancellationToken cancellationToken = default)
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO groups (id, name) VALUES (@id, @name)",
            cancellationToken,
            ("id", id),
            ("name", name)
        );
        return id;
    }

    public Task GrantGroupRoleAsync(Guid groupId, Guid roleId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "INSERT INTO group_roles (group_id, role_id) VALUES (@groupId, @roleId)",
            cancellationToken,
            ("groupId", groupId),
            ("roleId", roleId)
        );

    public Task AddUserToGroupAsync(Guid userId, Guid groupId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "INSERT INTO user_groups (user_id, group_id) VALUES (@userId, @groupId)",
            cancellationToken,
            ("userId", userId),
            ("groupId", groupId)
        );

    public async Task<Guid> CreateTrackAsync(
        string key,
        string name,
        bool isActive = true,
        CancellationToken cancellationToken = default
    )
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO tracks (id, key, name, is_active, allows_language_selection)
            VALUES (@id, @key, @name, @isActive, true)
            """,
            cancellationToken,
            ("id", id),
            ("key", key),
            ("name", name),
            ("isActive", isActive)
        );
        return id;
    }

    public async Task<Guid> CreateLanguageVersionAsync(
        string languageSlug,
        int judge0Id,
        CancellationToken cancellationToken = default
    )
    {
        Guid trackId = await CreateTrackAsync(
            $"track-{languageSlug}-{Guid.NewGuid():N}",
            languageSlug,
            cancellationToken: cancellationToken
        );

        return await CreateLanguageVersionOnTrackAsync(trackId, languageSlug, judge0Id, cancellationToken);
    }

    public async Task<Guid> CreateLanguageVersionOnTrackAsync(
        Guid trackId,
        string languageSlug,
        int judge0Id,
        CancellationToken cancellationToken = default
    )
    {
        Guid languageId = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO languages (id, name, slug, status, track_id)
            VALUES (@id, @name, @slug, 0, @trackId)
            """,
            cancellationToken,
            ("id", languageId),
            ("name", languageSlug),
            ("slug", languageSlug),
            ("trackId", trackId)
        );

        Guid versionId = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO language_versions (id, language_id, version, judge0_id, status, execution_mode)
            VALUES (@id, @languageId, @version, @judge0Id, 0, 0)
            """,
            cancellationToken,
            ("id", versionId),
            ("languageId", languageId),
            ("version", "1.0"),
            ("judge0Id", judge0Id)
        );

        return versionId;
    }

    public async Task<Guid> EnsureExecutionPipelineAsync(string name, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand selectCommand = connection.CreateCommand();
        selectCommand.CommandText = "SELECT id FROM execution_pipelines WHERE name = @name LIMIT 1";
        selectCommand.Parameters.AddWithValue("name", name);

        object? existing = await selectCommand.ExecuteScalarAsync(cancellationToken);
        if (existing is Guid existingId)
            return existingId;

        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO execution_pipelines (id, name) VALUES (@id, @name)",
            cancellationToken,
            ("id", id),
            ("name", name)
        );
        return id;
    }

    public async Task EnsureReactionTypeAsync(
        string key,
        string name,
        int sortOrder,
        CancellationToken cancellationToken = default
    )
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand selectCommand = connection.CreateCommand();
        selectCommand.CommandText = "SELECT id FROM problem_reaction_types WHERE key = @key LIMIT 1";
        selectCommand.Parameters.AddWithValue("key", key);

        object? existing = await selectCommand.ExecuteScalarAsync(cancellationToken);
        if (existing is Guid)
            return;

        await ExecuteAsync(
            """
            INSERT INTO problem_reaction_types (id, key, name, emoji, sort_order, is_enabled, created_at)
            VALUES (@id, @key, @name, null, @sortOrder, true, now())
            """,
            cancellationToken,
            ("id", Guid.NewGuid()),
            ("key", key),
            ("name", name),
            ("sortOrder", sortOrder)
        );
    }

    public async Task<Guid> CreateSubmissionAsync(
        Guid userId,
        Guid problemSetupId,
        SubmissionStatus status,
        SubmissionType type = SubmissionType.Submit,
        CancellationToken cancellationToken = default
    )
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO submissions (id, user_id, problem_setup_id, type, status, created_at, source_code, additional_files)
            VALUES (@id, @userId, @problemSetupId, @type, @status, now(), @sourceCode, @additionalFiles)
            """,
            cancellationToken,
            ("id", id),
            ("userId", userId),
            ("problemSetupId", problemSetupId),
            ("type", (int)type),
            ("status", (int)status),
            ("sourceCode", "print('hi')"),
            ("additionalFiles", "[]")
        );
        return id;
    }

    private async Task ExecuteAsync(
        string commandText,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters
    )
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = commandText;

        foreach ((string name, object value) in parameters)
            command.Parameters.AddWithValue(name, value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<Guid> EnsurePermissionAsync(
        string code,
        string description = "test permission",
        CancellationToken cancellationToken = default
    )
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO permissions (id, code, description)
            VALUES (@id, @code, @description)
            ON CONFLICT (code) DO UPDATE SET code = permissions.code
            RETURNING id
            """;
        command.Parameters.AddWithValue("id", Guid.NewGuid());
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("description", description);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result is Guid id ? id : throw new InvalidOperationException($"Could not ensure permission '{code}'.");
    }

    public async Task<IReadOnlyList<string>> GetProblemTagNamesAsync(
        Guid problemId,
        CancellationToken cancellationToken = default
    )
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.name
            FROM problem_tags pt
            JOIN tags t ON t.id = pt."TagsId"
            WHERE pt."ProblemsId" = @problemId
            ORDER BY t.name
            """;
        command.Parameters.AddWithValue("problemId", problemId);

        List<string> names = [];
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            names.Add(reader.GetString(0));

        return names;
    }

    private async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    public async Task<Guid> PublishProblemVersionAsync(
        Guid problemId,
        string title,
        string question,
        int versionNumber = 1,
        int difficulty = 100,
        int timeLimitMs = 1000,
        int memoryLimitMb = 256,
        CancellationToken cancellationToken = default
    )
    {
        Guid versionId = Guid.NewGuid();

        await ExecuteAsync(
            """
            INSERT INTO problem_versions (
                id, problem_id, version_number, state, title, question,
                difficulty, time_limit, memory_limit, published_at
            )
            VALUES (@id, @problemId, @versionNumber, 1, @title, @question,
                    @difficulty, @timeLimit, @memoryLimit, now())
            """,
            cancellationToken,
            ("id", versionId),
            ("problemId", problemId),
            ("versionNumber", versionNumber),
            ("title", title),
            ("question", question),
            ("difficulty", difficulty),
            ("timeLimit", timeLimitMs),
            ("memoryLimit", memoryLimitMb)
        );

        await ExecuteAsync(
            """
            INSERT INTO problem_version_setups (
                id, problem_version_id, problem_setup_id, language_version_id, initial_code, function_name
            )
            SELECT gen_random_uuid(), @versionId, s.id, s.language_version_id, s.initial_code, s.function_name
            FROM problem_setups s
            WHERE s.problem_id = @problemId
            """,
            cancellationToken,
            ("versionId", versionId),
            ("problemId", problemId)
        );

        await ExecuteAsync(
            "UPDATE problems SET published_version_id = @versionId WHERE id = @problemId",
            cancellationToken,
            ("versionId", versionId),
            ("problemId", problemId)
        );

        return versionId;
    }

    public async Task PinSubmissionToVersionAsync(
        Guid submissionId,
        Guid problemVersionId,
        CancellationToken cancellationToken = default
    ) =>
        await ExecuteAsync(
            "UPDATE submissions SET problem_version_id = @versionId WHERE id = @submissionId",
            cancellationToken,
            ("submissionId", submissionId),
            ("versionId", problemVersionId)
        );

    public async Task<Guid> GetFirstProblemSetupIdAsync(Guid problemId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM problem_setups WHERE problem_id = @problemId LIMIT 1";
        command.Parameters.AddWithValue("problemId", problemId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);

        return result is Guid id ? id : throw new InvalidOperationException("Problem has no setups.");
    }

    public async Task AttachGenerationSpecAsync(
        Guid setupId,
        string outputValueType = "integer",
        int targetCaseCount = 5,
        CancellationToken cancellationToken = default
    )
    {
        Guid specId = Guid.NewGuid();

        await ExecuteAsync(
            """
            INSERT INTO test_case_generation_specs
                (id, problem_setup_id, parameters, output_value_type, target_case_count, seed, version, created_at)
            VALUES (@id, @setupId, @parameters::jsonb, @outputValueType, @targetCaseCount, 1, 1, NOW())
            """,
            cancellationToken,
            ("id", specId),
            ("setupId", setupId),
            ("parameters", "[]"),
            ("outputValueType", outputValueType),
            ("targetCaseCount", targetCaseCount)
        );

        await ExecuteAsync(
            "UPDATE problem_setups SET generation_spec_id = @specId WHERE id = @setupId",
            cancellationToken,
            ("specId", specId),
            ("setupId", setupId)
        );
    }

    public async Task<IReadOnlyList<Guid>> GetGenerationJobSetupIdsAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT problem_setup_id FROM test_case_generation_jobs";

        List<Guid> ids = [];
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            ids.Add(reader.GetGuid(0));

        return ids;
    }

    public async Task<string> GetProblemSlugAsync(Guid problemId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT slug FROM problems WHERE id = @problemId";
        command.Parameters.AddWithValue("problemId", problemId);

        object? result = await command.ExecuteScalarAsync(cancellationToken);

        return result as string ?? throw new InvalidOperationException("Problem not found.");
    }

    public async Task MarkProblemPublishedAsync(Guid problemId, CancellationToken cancellationToken = default) =>
        await ExecuteAsync(
            "UPDATE problems SET status = 2 WHERE id = @problemId",
            cancellationToken,
            ("problemId", problemId)
        );

    public async Task<Guid> CreateProblemPoolAsync(string key, CancellationToken cancellationToken = default)
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO problem_pools (id, key, name, created_at) VALUES (@id, @key, @name, now())",
            cancellationToken,
            ("id", id),
            ("key", key),
            ("name", key)
        );
        return id;
    }

    public async Task<Guid> CreateGameModeAsync(
        string key,
        string name,
        int minPlayers,
        int maxPlayers,
        Guid defaultPoolId,
        CancellationToken cancellationToken = default
    )
    {
        Guid id = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO game_modes
                (id, key, name, description, is_built_in, is_active, min_players, max_players, created_at, default_pool_id)
            VALUES
                (@id, @key, @name, @name, true, true, @minPlayers, @maxPlayers, now(), @defaultPoolId)
            """,
            cancellationToken,
            ("id", id),
            ("key", key),
            ("name", name),
            ("minPlayers", minPlayers),
            ("maxPlayers", maxPlayers),
            ("defaultPoolId", defaultPoolId)
        );
        return id;
    }

    public async Task<Guid> CreatePendingGameAsync(
        Guid gameModeId,
        Guid poolId,
        Guid hostUserId,
        int timeLimitInSeconds = 600,
        CancellationToken cancellationToken = default
    )
    {
        Guid gameId = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO games
                (id, game_mode_id, join_code, time_limit_in_seconds, skips_enabled, status, created_at, pool_id)
            VALUES
                (@id, @gameModeId, @joinCode, @timeLimitInSeconds, true, 0, now(), @poolId)
            """,
            cancellationToken,
            ("id", gameId),
            ("gameModeId", gameModeId),
            ("joinCode", gameId.ToString("N")[..7].ToUpperInvariant()),
            ("timeLimitInSeconds", timeLimitInSeconds),
            ("poolId", poolId)
        );

        await ExecuteAsync(
            "INSERT INTO game_participants (id, game_id, user_id, seat_no, joined_at) VALUES (@id, @gameId, @userId, 1, now())",
            cancellationToken,
            ("id", Guid.NewGuid()),
            ("gameId", gameId),
            ("userId", hostUserId)
        );

        return gameId;
    }

    public async Task<Guid> CreateAchievementDefinitionAsync(
        string code,
        string name,
        AchievementCategory category = AchievementCategory.Solving,
        AchievementTier tier = AchievementTier.Bronze,
        AchievementStat? criteriaStat = AchievementStat.AcceptedSolveCount,
        int? criteriaThreshold = 1,
        bool isSecret = false,
        bool isActive = true,
        string description = "test achievement",
        string iconKey = "test-icon",
        CancellationToken cancellationToken = default
    )
    {
        Guid definitionId = Guid.NewGuid();

        await ExecuteAsync(
            """
            INSERT INTO achievement_definitions
                (id, code, name, description, category, tier, icon_key, is_secret, is_active,
                 criteria_type, criteria_stat, criteria_threshold, custom_rule_key, created_at)
            VALUES (@id, @code, @name, @description, @category, @tier, @iconKey, @isSecret, @isActive,
                    @criteriaType, @criteriaStat, @criteriaThreshold, null, now())
            """,
            cancellationToken,
            ("id", definitionId),
            ("code", code),
            ("name", name),
            ("description", description),
            ("category", (int)category),
            ("tier", (int)tier),
            ("iconKey", iconKey),
            ("isSecret", isSecret),
            ("isActive", isActive),
            ("criteriaType", (int)AchievementCriteriaType.Threshold),
            ("criteriaStat", criteriaStat.HasValue ? (int)criteriaStat.Value : DBNull.Value),
            ("criteriaThreshold", criteriaThreshold.HasValue ? criteriaThreshold.Value : DBNull.Value)
        );

        return definitionId;
    }

    public Task AwardAchievementAsync(
        Guid userId,
        Guid definitionId,
        DateTime? earnedAt = null,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(
            """
            INSERT INTO user_achievements (id, user_id, achievement_definition_id, earned_at)
            VALUES (@id, @userId, @definitionId, @earnedAt)
            """,
            cancellationToken,
            ("id", Guid.NewGuid()),
            ("userId", userId),
            ("definitionId", definitionId),
            ("earnedAt", earnedAt ?? DateTime.UtcNow)
        );

    public Task SetUserStatsAsync(
        Guid userId,
        int acceptedSolveCount = 0,
        int longestSolveStreak = 0,
        int gamesPlayed = 0,
        int gamesWon = 0,
        int longestWinStreak = 0,
        int bugReportsSubmitted = 0,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(
            """
            INSERT INTO user_stats
                (id, user_id, accepted_solve_count, current_solve_streak, longest_solve_streak,
                 games_played, games_won, games_lost, games_drawn, current_win_streak,
                 longest_win_streak, bug_reports_submitted, solved_difficulty_mask)
            VALUES (@id, @userId, @acceptedSolveCount, 0, @longestSolveStreak,
                    @gamesPlayed, @gamesWon, 0, 0, 0,
                    @longestWinStreak, @bugReportsSubmitted, 0)
            ON CONFLICT (user_id) DO UPDATE SET
                accepted_solve_count = excluded.accepted_solve_count,
                longest_solve_streak = excluded.longest_solve_streak,
                games_played = excluded.games_played,
                games_won = excluded.games_won,
                longest_win_streak = excluded.longest_win_streak,
                bug_reports_submitted = excluded.bug_reports_submitted
            """,
            cancellationToken,
            ("id", Guid.NewGuid()),
            ("userId", userId),
            ("acceptedSolveCount", acceptedSolveCount),
            ("longestSolveStreak", longestSolveStreak),
            ("gamesPlayed", gamesPlayed),
            ("gamesWon", gamesWon),
            ("longestWinStreak", longestWinStreak),
            ("bugReportsSubmitted", bugReportsSubmitted)
        );
}