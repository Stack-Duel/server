ALTER TABLE public.user_achievement_stat_languages RENAME TO user_stat_languages;

ALTER TABLE public.user_stat_languages
	RENAME COLUMN user_achievement_stats_id TO user_stats_id;
