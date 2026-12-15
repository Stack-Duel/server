DO $$
BEGIN
	IF EXISTS (
		SELECT 1 FROM pg_constraint WHERE conname = 'PK_user_achievement_stat_languages'
	) THEN
		ALTER TABLE public.user_stat_languages
			RENAME CONSTRAINT "PK_user_achievement_stat_languages" TO "PK_user_stat_languages";
	END IF;

	IF EXISTS (
		SELECT 1 FROM pg_constraint WHERE conname = 'FK_user_achievement_stat_languages_languages_language_id'
	) THEN
		ALTER TABLE public.user_stat_languages
			RENAME CONSTRAINT "FK_user_achievement_stat_languages_languages_language_id"
			TO "FK_user_stat_languages_languages_language_id";
	END IF;

	IF EXISTS (
		SELECT 1 FROM pg_constraint WHERE conname = 'FK_user_achievement_stat_languages_user_achievement_stats_user~'
	) THEN
		ALTER TABLE public.user_stat_languages
			RENAME CONSTRAINT "FK_user_achievement_stat_languages_user_achievement_stats_user~"
			TO "FK_user_stat_languages_user_stats_user_stats_id";
	END IF;

	IF EXISTS (
		SELECT 1 FROM pg_class WHERE relname = 'IX_user_achievement_stat_languages_language_id'
	) THEN
		ALTER INDEX public."IX_user_achievement_stat_languages_language_id"
			RENAME TO "IX_user_stat_languages_language_id";
	END IF;

	IF EXISTS (
		SELECT 1 FROM pg_class WHERE relname = 'IX_user_achievement_stat_languages_user_achievement_stats_id_l~'
	) THEN
		ALTER INDEX public."IX_user_achievement_stat_languages_user_achievement_stats_id_l~"
			RENAME TO "IX_user_stat_languages_user_stats_id_language_id";
	END IF;
END
$$;
