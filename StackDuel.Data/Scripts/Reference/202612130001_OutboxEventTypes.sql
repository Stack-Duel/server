INSERT INTO public.event_types (id, code, description)
VALUES
	('7d09b1c2-9172-4eb4-a926-774b8d124bfd', 'submission.accepted', 'A submitted solution was accepted.'),
	('85218874-1336-495a-9d1d-523dcbc045f5', 'game.completed', 'A game reached a completed state.'),
	('d659b2b9-da8a-4d37-9c00-b560da584ebc', 'bug.reported', 'A user submitted a bug report.')
ON CONFLICT (code) DO NOTHING;
