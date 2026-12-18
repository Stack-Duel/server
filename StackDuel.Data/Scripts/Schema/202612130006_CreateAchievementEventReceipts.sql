CREATE TABLE public.achievement_event_receipts (
	outbox_message_id uuid NOT NULL,
	processed_at timestamp with time zone NOT NULL,
	CONSTRAINT "PK_achievement_event_receipts" PRIMARY KEY (outbox_message_id),
	CONSTRAINT "CK_achievement_event_receipts_outbox_message_id" CHECK (outbox_message_id <> '00000000-0000-0000-0000-000000000000')
);
