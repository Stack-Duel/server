-- Rewrites stored generation parameter specs from the flat field shape
-- {"Name","ValueType","Min","Max","LengthMin","LengthMax","Charset"} into the constraint list
-- shape {"Name","ValueType","Constraints":[...]}. Rows already carrying "Constraints" are left
-- alone, so re-running changes nothing.

CREATE OR REPLACE FUNCTION pg_temp.generation_constraints(parameter jsonb)
RETURNS jsonb
LANGUAGE sql
IMMUTABLE
AS $$
    SELECT COALESCE(jsonb_agg(constraint_value), '[]'::jsonb)
    FROM (
        SELECT jsonb_build_object(
            'Kind', 'range',
            'Min', COALESCE(parameter -> 'Min', 'null'::jsonb),
            'Max', COALESCE(parameter -> 'Max', 'null'::jsonb)
        ) AS constraint_value
        WHERE jsonb_typeof(parameter -> 'Min') = 'number'
           OR jsonb_typeof(parameter -> 'Max') = 'number'

        UNION ALL

        SELECT jsonb_build_object(
            'Kind', 'length',
            'Min', COALESCE(parameter -> 'LengthMin', 'null'::jsonb),
            'Max', COALESCE(parameter -> 'LengthMax', 'null'::jsonb)
        )
        WHERE jsonb_typeof(parameter -> 'LengthMin') = 'number'
           OR jsonb_typeof(parameter -> 'LengthMax') = 'number'

        UNION ALL

        SELECT jsonb_build_object('Kind', 'charset', 'Chars', parameter -> 'Charset')
        WHERE jsonb_typeof(parameter -> 'Charset') = 'string'
    ) AS built
$$;

CREATE OR REPLACE FUNCTION pg_temp.migrate_generation_parameters(parameters jsonb)
RETURNS jsonb
LANGUAGE sql
IMMUTABLE
AS $$
    SELECT COALESCE(
        jsonb_agg(
            CASE
                WHEN parameter ? 'Constraints' THEN parameter
                ELSE jsonb_build_object(
                    'Name', parameter -> 'Name',
                    'ValueType', parameter -> 'ValueType',
                    'Constraints', pg_temp.generation_constraints(parameter)
                )
            END
            ORDER BY ordinality
        ),
        '[]'::jsonb
    )
    FROM jsonb_array_elements(parameters) WITH ORDINALITY AS element(parameter, ordinality)
$$;

UPDATE public.problem_generation_parameters
SET parameters = pg_temp.migrate_generation_parameters(parameters)
WHERE EXISTS (
    SELECT 1
    FROM jsonb_array_elements(parameters) AS element(parameter)
    WHERE NOT (parameter ? 'Constraints')
);

UPDATE public.test_case_generation_specs
SET parameters = pg_temp.migrate_generation_parameters(parameters)
WHERE EXISTS (
    SELECT 1
    FROM jsonb_array_elements(parameters) AS element(parameter)
    WHERE NOT (parameter ? 'Constraints')
);

UPDATE public.test_case_generation_jobs
SET parameters = pg_temp.migrate_generation_parameters(parameters)
WHERE EXISTS (
    SELECT 1
    FROM jsonb_array_elements(parameters) AS element(parameter)
    WHERE NOT (parameter ? 'Constraints')
);
