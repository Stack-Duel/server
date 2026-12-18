ALTER TABLE public.achievement_definitions
    DROP CONSTRAINT IF EXISTS ck_achievement_definitions_criteria;

ALTER TABLE public.achievement_definitions
    ADD CONSTRAINT ck_achievement_definitions_criteria CHECK (
        (
            criteria_type = 0
            AND criteria_stat IS NOT NULL
            AND criteria_threshold IS NOT NULL
            AND criteria_threshold > 0
            AND custom_rule_key IS NULL
        )
        OR (
            criteria_type = 1
            AND custom_rule_key IS NOT NULL
            AND criteria_stat IS NULL
            AND criteria_threshold IS NULL
        )
    );
