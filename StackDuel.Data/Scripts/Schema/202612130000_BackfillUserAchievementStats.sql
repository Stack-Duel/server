INSERT INTO public.user_achievement_stats (id, user_id)
SELECT gen_random_uuid(), u.id
FROM public.users AS u
ON CONFLICT (user_id) DO NOTHING;
