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
