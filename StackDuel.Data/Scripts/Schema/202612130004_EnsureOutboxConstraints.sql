DO $$
DECLARE
	constraint_name text;
BEGIN
	IF NOT EXISTS (
		SELECT 1
		FROM information_schema.columns
		WHERE table_schema = 'public' AND table_name = 'event_types' AND column_name = 'id'
	) THEN
		ALTER TABLE public.event_types ADD COLUMN id uuid;
		UPDATE public.event_types SET id = gen_random_uuid() WHERE id IS NULL;
		ALTER TABLE public.event_types ALTER COLUMN id SET DEFAULT gen_random_uuid();
		ALTER TABLE public.event_types ALTER COLUMN id SET NOT NULL;
	END IF;

	IF NOT EXISTS (
		SELECT 1
		FROM pg_constraint
		WHERE conrelid = 'public.event_types'::regclass AND conname = 'AK_event_types_code'
	) THEN
		ALTER TABLE public.event_types ADD CONSTRAINT "AK_event_types_code" UNIQUE (code);
	END IF;

	IF EXISTS (
		SELECT 1
		FROM information_schema.columns
		WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'event_type_code'
	) THEN
		ALTER TABLE public.outbox_messages ADD COLUMN event_type_id uuid;
		UPDATE public.outbox_messages AS message
		SET event_type_id = event_type.id
		FROM public.event_types AS event_type
		WHERE event_type.code = message.event_type_code;

		IF EXISTS (SELECT 1 FROM public.outbox_messages WHERE event_type_id IS NULL) THEN
			RAISE EXCEPTION 'Cannot migrate outbox messages: an event type is missing from public.event_types.';
		END IF;

		ALTER TABLE public.outbox_messages ALTER COLUMN event_type_id SET NOT NULL;
		FOR constraint_name IN
			SELECT constraint_row.conname
			FROM pg_constraint AS constraint_row
			JOIN pg_attribute AS column_row
				ON column_row.attrelid = constraint_row.conrelid
				AND column_row.attnum = ANY(constraint_row.conkey)
			WHERE constraint_row.conrelid = 'public.outbox_messages'::regclass
			  AND constraint_row.contype IN ('f', 'u')
			  AND column_row.attname = 'event_type_code'
		LOOP
			EXECUTE format('ALTER TABLE public.outbox_messages DROP CONSTRAINT %I', constraint_name);
		END LOOP;
		ALTER TABLE public.outbox_messages DROP COLUMN event_type_code;
	END IF;

	IF EXISTS (
		SELECT 1
		FROM pg_constraint
		WHERE conrelid = 'public.event_types'::regclass
		  AND conname = 'PK_event_types'
		  AND pg_get_constraintdef(oid) <> 'PRIMARY KEY (id)'
	) THEN
		ALTER TABLE public.event_types DROP CONSTRAINT "PK_event_types";
		ALTER TABLE public.event_types ADD CONSTRAINT "PK_event_types" PRIMARY KEY (id);
	END IF;

	IF NOT EXISTS (
		SELECT 1
		FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'FK_outbox_messages_event_types_event_type_id'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "FK_outbox_messages_event_types_event_type_id"
			FOREIGN KEY (event_type_id) REFERENCES public.event_types (id) ON DELETE RESTRICT;
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.event_types'::regclass AND conname = 'CK_event_types_code'
	) THEN
		ALTER TABLE public.event_types
			ADD CONSTRAINT "CK_event_types_code"
			CHECK (code = btrim(code) AND code ~ '^[a-z][a-z0-9]*([.][a-z][a-z0-9]*)*$');
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.event_types'::regclass AND conname = 'CK_event_types_description'
	) THEN
		ALTER TABLE public.event_types
			ADD CONSTRAINT "CK_event_types_description"
			CHECK (length(btrim(description)) > 0);
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_event_type_id'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_event_type_id"
			CHECK (event_type_id <> '00000000-0000-0000-0000-000000000000');
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_aggregate_type'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_aggregate_type"
			CHECK (aggregate_type = btrim(aggregate_type) AND length(aggregate_type) > 0);
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_aggregate_id'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_aggregate_id"
			CHECK (aggregate_id <> '00000000-0000-0000-0000-000000000000');
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_payload_object'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_payload_object"
			CHECK (jsonb_typeof(payload) = 'object');
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_attempt_count'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_attempt_count"
			CHECK (attempt_count >= 0);
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_lock_pair'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_lock_pair"
			CHECK ((locked_by IS NULL) = (locked_until IS NULL));
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_lock_owner'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_lock_owner"
			CHECK (locked_by IS NULL OR length(btrim(locked_by)) > 0);
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'CK_outbox_messages_published_unlocked'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "CK_outbox_messages_published_unlocked"
			CHECK (published_at IS NULL OR (locked_by IS NULL AND locked_until IS NULL));
	END IF;

	IF NOT EXISTS (
		SELECT 1 FROM pg_constraint
		WHERE conrelid = 'public.outbox_messages'::regclass AND conname = 'AK_outbox_messages_event_aggregate'
	) THEN
		ALTER TABLE public.outbox_messages
			ADD CONSTRAINT "AK_outbox_messages_event_aggregate"
			UNIQUE (event_type_id, aggregate_type, aggregate_id);
	END IF;
END $$;

CREATE INDEX IF NOT EXISTS "IX_outbox_messages_pending"
	ON public.outbox_messages (available_at, created_at)
	WHERE published_at IS NULL;

CREATE INDEX IF NOT EXISTS "IX_outbox_messages_published_cleanup"
	ON public.outbox_messages (published_at)
	WHERE published_at IS NOT NULL;
