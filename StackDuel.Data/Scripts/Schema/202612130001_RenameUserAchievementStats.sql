ALTER TABLE public.user_achievement_stats RENAME TO user_stats;

ALTER TABLE public.user_stats
	RENAME CONSTRAINT "PK_user_achievement_stats" TO "PK_user_stats";

ALTER TABLE public.user_stats
	RENAME CONSTRAINT "FK_user_achievement_stats_users_user_id" TO "FK_user_stats_users_user_id";

ALTER INDEX public."IX_user_achievement_stats_user_id"
	RENAME TO "IX_user_stats_user_id";
