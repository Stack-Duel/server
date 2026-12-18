CREATE TABLE public.event_types (
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    code character varying(100) NOT NULL,
    description character varying(500) NOT NULL,
    CONSTRAINT "PK_event_types" PRIMARY KEY (id),
    CONSTRAINT "AK_event_types_code" UNIQUE (code),
    CONSTRAINT "CK_event_types_code" CHECK (code = btrim(code) AND code ~ '^[a-z][a-z0-9]*([.][a-z][a-z0-9]*)*$'),
    CONSTRAINT "CK_event_types_description" CHECK (length(btrim(description)) > 0)
);

CREATE TABLE public.outbox_messages (
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    event_type_id uuid NOT NULL,
    schema_version smallint NOT NULL DEFAULT 1,
    aggregate_type character varying(100) NOT NULL,
    aggregate_id uuid NOT NULL,
    payload jsonb NOT NULL,
    occurred_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    available_at timestamptz NOT NULL DEFAULT now(),
    attempt_count integer NOT NULL DEFAULT 0,
    locked_by character varying(200),
    locked_until timestamptz,
    published_at timestamptz,
    last_error text,

    CONSTRAINT "PK_outbox_messages" PRIMARY KEY (id),
    CONSTRAINT "FK_outbox_messages_event_types_event_type_id"
        FOREIGN KEY (event_type_id)
        REFERENCES public.event_types (id)
        ON DELETE RESTRICT,
    CONSTRAINT "CK_outbox_messages_event_type_id" CHECK (event_type_id <> '00000000-0000-0000-0000-000000000000'),
    CONSTRAINT "CK_outbox_messages_schema_version" CHECK (schema_version > 0),
    CONSTRAINT "CK_outbox_messages_aggregate_type" CHECK (aggregate_type = btrim(aggregate_type) AND length(aggregate_type) > 0),
    CONSTRAINT "CK_outbox_messages_aggregate_id" CHECK (aggregate_id <> '00000000-0000-0000-0000-000000000000'),
    CONSTRAINT "CK_outbox_messages_payload_object" CHECK (jsonb_typeof(payload) = 'object'),
    CONSTRAINT "CK_outbox_messages_attempt_count" CHECK (attempt_count >= 0),
    CONSTRAINT "CK_outbox_messages_lock_pair" CHECK ((locked_by IS NULL) = (locked_until IS NULL)),
    CONSTRAINT "CK_outbox_messages_lock_owner" CHECK (locked_by IS NULL OR length(btrim(locked_by)) > 0),
    CONSTRAINT "CK_outbox_messages_published_unlocked" CHECK (published_at IS NULL OR (locked_by IS NULL AND locked_until IS NULL)),
    CONSTRAINT "AK_outbox_messages_event_aggregate" UNIQUE (event_type_id, aggregate_type, aggregate_id)
);

CREATE INDEX "IX_outbox_messages_pending"
    ON public.outbox_messages (available_at, created_at)
    WHERE published_at IS NULL;

CREATE INDEX "IX_outbox_messages_published_cleanup"
    ON public.outbox_messages (published_at)
    WHERE published_at IS NOT NULL;
