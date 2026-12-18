WITH accepted_submissions AS (
	SELECT
		s.user_id,
		(s.created_at AT TIME ZONE 'UTC')::date AS solve_date_utc,
		lv.language_id,
		CASE
			WHEN coalesce(pv.difficulty, p.difficulty) <= 200 THEN 1
			WHEN coalesce(pv.difficulty, p.difficulty) <= 500 THEN 2
			WHEN coalesce(pv.difficulty, p.difficulty) <= 1000 THEN 3
			WHEN coalesce(pv.difficulty, p.difficulty) <= 2000 THEN 4
			ELSE 5
		END AS difficulty_tier
	FROM public.submissions AS s
	JOIN public.problem_setups AS ps ON ps.id = s.problem_setup_id
	LEFT JOIN public.problem_version_setups AS pvs
		ON pvs.problem_setup_id = ps.id
		AND pvs.problem_version_id = s.problem_version_id
	JOIN public.language_versions AS lv ON lv.id = coalesce(pvs.language_version_id, ps.language_version_id)
	JOIN public.problems AS p ON p.id = ps.problem_id
	LEFT JOIN public.problem_versions AS pv ON pv.id = s.problem_version_id
	WHERE s.status = 2
	  AND s.type = 1
),
solve_days AS (
	SELECT DISTINCT user_id, solve_date_utc
	FROM accepted_submissions
),
numbered_solve_days AS (
	SELECT
		user_id,
		solve_date_utc,
		solve_date_utc - row_number() OVER (PARTITION BY user_id ORDER BY solve_date_utc)::integer AS streak_group
	FROM solve_days
),
solve_streak_runs AS (
	SELECT user_id, streak_group, max(solve_date_utc) AS last_day, count(*)::integer AS days
	FROM numbered_solve_days
	GROUP BY user_id, streak_group
),
solve_streak_stats AS (
	SELECT
		user_id,
		max(days)::integer AS longest_solve_streak,
		CASE
			WHEN max(last_day) >= current_date - 1 THEN (array_agg(days ORDER BY last_day DESC))[1]::integer
			ELSE 0
		END AS current_solve_streak,
		max(last_day) AS last_solve_date_utc
	FROM solve_streak_runs
	GROUP BY user_id
),
solve_stats AS (
	SELECT
		user_id,
		count(*)::integer AS accepted_solve_count,
		bit_or(1 << (difficulty_tier - 1)) AS solved_difficulty_mask
	FROM accepted_submissions
	GROUP BY user_id
),
ranked_game_participants AS (
	SELECT
		gp.user_id,
		g.id AS game_id,
		g.ended_at,
		gm.max_players,
		gp.score,
		max(gp.score) OVER (PARTITION BY g.id) AS max_score
	FROM public.games AS g
	JOIN public.game_modes AS gm ON gm.id = g.game_mode_id
	JOIN public.game_participants AS gp ON gp.game_id = g.id
	WHERE g.status = 2
),
completed_game_participants AS (
	SELECT
		ranked.*,
		count(*) FILTER (WHERE score = max_score) OVER (PARTITION BY game_id) AS top_scorer_count
	FROM ranked_game_participants AS ranked
),
completed_game_outcomes AS (
	SELECT
		user_id,
		game_id,
		ended_at,
		CASE
			WHEN max_players <= 1 THEN 'Solo'
			WHEN score < max_score THEN 'Lost'
			WHEN top_scorer_count > 1 THEN 'Drawn'
			ELSE 'Won'
		END AS outcome
	FROM completed_game_participants
),
game_totals AS (
	SELECT
		user_id,
		count(*)::integer AS games_played,
		count(*) FILTER (WHERE outcome = 'Won')::integer AS games_won,
		count(*) FILTER (WHERE outcome = 'Lost')::integer AS games_lost,
		count(*) FILTER (WHERE outcome = 'Drawn')::integer AS games_drawn
	FROM completed_game_outcomes
	GROUP BY user_id
),
ranked_competitive_games AS (
	SELECT
		user_id,
		game_id,
		ended_at,
		outcome,
		sum(CASE WHEN outcome = 'Lost' THEN 1 ELSE 0 END) OVER (
			PARTITION BY user_id ORDER BY ended_at, game_id ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
		) AS loss_group
	FROM completed_game_outcomes
	WHERE outcome <> 'Solo'
),
win_streak_runs AS (
	SELECT
		user_id,
		loss_group,
		count(*) FILTER (WHERE outcome = 'Won')::integer AS wins
	FROM ranked_competitive_games
	GROUP BY user_id, loss_group
),
win_streak_stats AS (
	SELECT
		user_id,
		max(wins)::integer AS longest_win_streak,
		(array_agg(wins ORDER BY loss_group DESC))[1]::integer AS current_win_streak
	FROM win_streak_runs
	GROUP BY user_id
),
bug_report_stats AS (
	SELECT user_id, count(*)::integer AS bug_reports_submitted
	FROM public.feedback_submissions
	WHERE type = 0
	GROUP BY user_id
)
INSERT INTO public.user_stats (
	id,
	user_id,
	accepted_solve_count,
	solved_difficulty_mask,
	current_solve_streak,
	longest_solve_streak,
	last_solve_date_utc,
	games_played,
	games_won,
	games_lost,
	games_drawn,
	current_win_streak,
	longest_win_streak,
	bug_reports_submitted
)
SELECT
	gen_random_uuid(),
	u.id,
	coalesce(ss.accepted_solve_count, 0),
	coalesce(ss.solved_difficulty_mask, 0),
	coalesce(sst.current_solve_streak, 0),
	coalesce(sst.longest_solve_streak, 0),
	sst.last_solve_date_utc,
	coalesce(gt.games_played, 0),
	coalesce(gt.games_won, 0),
	coalesce(gt.games_lost, 0),
	coalesce(gt.games_drawn, 0),
	coalesce(wst.current_win_streak, 0),
	coalesce(wst.longest_win_streak, 0),
	coalesce(br.bug_reports_submitted, 0)
FROM public.users AS u
LEFT JOIN solve_stats AS ss ON ss.user_id = u.id
LEFT JOIN solve_streak_stats AS sst ON sst.user_id = u.id
LEFT JOIN game_totals AS gt ON gt.user_id = u.id
LEFT JOIN win_streak_stats AS wst ON wst.user_id = u.id
LEFT JOIN bug_report_stats AS br ON br.user_id = u.id
ON CONFLICT (user_id) DO UPDATE SET
	accepted_solve_count = excluded.accepted_solve_count,
	solved_difficulty_mask = excluded.solved_difficulty_mask,
	current_solve_streak = excluded.current_solve_streak,
	longest_solve_streak = excluded.longest_solve_streak,
	last_solve_date_utc = excluded.last_solve_date_utc,
	games_played = excluded.games_played,
	games_won = excluded.games_won,
	games_lost = excluded.games_lost,
	games_drawn = excluded.games_drawn,
	current_win_streak = excluded.current_win_streak,
	longest_win_streak = excluded.longest_win_streak,
	bug_reports_submitted = excluded.bug_reports_submitted;

DELETE FROM public.user_stat_languages;

WITH accepted_languages AS (
	SELECT DISTINCT s.user_id, lv.language_id
	FROM public.submissions AS s
	JOIN public.problem_setups AS ps ON ps.id = s.problem_setup_id
	LEFT JOIN public.problem_version_setups AS pvs
		ON pvs.problem_setup_id = ps.id
		AND pvs.problem_version_id = s.problem_version_id
	JOIN public.language_versions AS lv ON lv.id = coalesce(pvs.language_version_id, ps.language_version_id)
	WHERE s.status = 2
	  AND s.type = 1
)
INSERT INTO public.user_stat_languages (id, language_id, user_stats_id)
SELECT gen_random_uuid(), accepted_languages.language_id, stats.id
FROM accepted_languages
JOIN public.user_stats AS stats ON stats.user_id = accepted_languages.user_id
ON CONFLICT (user_stats_id, language_id) DO NOTHING;

INSERT INTO public.user_achievements (id, user_id, achievement_definition_id, earned_at)
SELECT
	gen_random_uuid(),
	stats.user_id,
	definition.id,
	now()
FROM public.user_stats AS stats
JOIN public.achievement_definitions AS definition
	ON definition.is_active
   AND definition.criteria_type = 0
   AND definition.criteria_threshold IS NOT NULL
   AND CASE definition.criteria_stat
		WHEN 0 THEN stats.accepted_solve_count
		WHEN 1 THEN
			(stats.solved_difficulty_mask & 1)
			+ ((stats.solved_difficulty_mask >> 1) & 1)
			+ ((stats.solved_difficulty_mask >> 2) & 1)
			+ ((stats.solved_difficulty_mask >> 3) & 1)
			+ ((stats.solved_difficulty_mask >> 4) & 1)
		WHEN 2 THEN (
			SELECT count(*)::integer
			FROM public.user_stat_languages AS language
			WHERE language.user_stats_id = stats.id
		)
		WHEN 3 THEN stats.longest_solve_streak
		WHEN 4 THEN stats.games_played
		WHEN 5 THEN stats.games_won
		WHEN 6 THEN stats.longest_win_streak
		WHEN 7 THEN stats.bug_reports_submitted
		ELSE 0
	END >= definition.criteria_threshold
ON CONFLICT (user_id, achievement_definition_id) DO NOTHING;
