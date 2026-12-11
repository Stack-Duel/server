# Design: generation constraint engine

Replaces the flag-per-predicate shape of `GenerationParameterSpec` with a constraint list and a
staged pipeline, so new predicates (`sorted`, `distinct`) and new value types (`Node`,
`LinkedList`) are additive rather than edits to every switch and validator.

## Why the current shape does not scale

`GenerationParameterSpec(Name, ValueType, Min, Max, LengthMin, LengthMax, Charset)` pairs every
capability with a nullable field, and every field has to be cross-checked against the value type
by hand:

- `GenerationValueTypes` carries one predicate per capability (`SupportsRange`, `SupportsLength`,
  `SupportsCharset`).
- `GenerationParameterSpecValidator` spends roughly three rules per field: a self-check, a
  pairwise check, and a "this type has no such field" check.
- `BogusTestCaseGeneratorService` switches on `ValueType` and reads the fields positionally, with
  defaults inlined at each use (`parameter.Min ?? -1000`).

Adding `sorted` and `distinct` means two more fields, two more capability predicates, six more
validator rules, and new branches in the generator. Adding `Node` means a value type that has
none of the existing fields and needs several new ones. The cost per addition grows with what is
already there, which is the thing to fix.

## Model

### Constraints are data, in a list

```
GenerationParameterSpec(
    string Name,
    string ValueType,
    IReadOnlyList<GenerationConstraint> Constraints
)
```

`GenerationConstraint` is a closed hierarchy of small records, each with a stable `Kind`
discriminator:

| Constraint | Carries | Applies to |
|---|---|---|
| `Range` | `Min`, `Max` | numeric scalars, numeric sequence elements |
| `Length` | `Min`, `Max` | text, sequences |
| `Charset` | `Chars` | text |
| `Distinct` | nothing | sequences |
| `Sorted` | `Direction` | sequences |

`Min`/`Max`/`LengthMin`/`LengthMax`/`Charset` stop being special: they become three ordinary
constraint kinds. Nothing in the engine knows the difference between a constraint that shipped
first and one added later.

The closed set is deliberate. A free-form expression language would be unsafe to accept from an
untrusted author, impossible to validate for feasibility, and impossible to render as the
constraints block a solver reads.

### Value types are described, not hardcoded

```
GenerationTypeDescriptor(
    string Name,
    GenerationTypeKind Kind,                  // Scalar | Text | Sequence | Composite
    IReadOnlySet<string> AllowedConstraintKinds,
    IReadOnlyList<GenerationTypeField> Fields // Composite only
)
```

A catalog resolves descriptors by name. Applicability stops being a hand-written predicate per
capability and becomes one question: is this constraint kind in this descriptor's allowed set?
That is what collapses the validator.

### Stages, because composition order is the whole problem

Constraints must not each mutate the value independently. "Dedupe then sort" and "sort then
dedupe" differ, and dedupe can drop a sequence below its own `Length` minimum. So every
constraint declares a stage, and the generator runs stages rather than constraints:

1. **Draw** — `Range`, `Length`, `Charset` configure the initial draw. They never see a value.
2. **Shape** — `Distinct`, `Sorted` transform the drawn value, in declared order.
3. **Assert** — post-conditions verified before the case is accepted.

```
IGenerationConstraintHandler
    string Kind { get; }
    GenerationStage Stage { get; }
    int Order { get; }
    void Apply(GenerationContext context);
```

This mirrors `IBatchCodeTemplateStrategy` with its resolver, and `IExecutionEngineStrategy`.

Shaping is generate-then-transform, never reject-and-retry: rejection sampling can loop forever
on a tight range, while transformation is deterministic and keeps the seed meaningful.

**The bug to avoid.** Dedupe shrinks a sequence, which can violate its `Length` minimum. The draw
must over-sample from the candidate pool and dedupe *down* to the target length. Deduping and
accepting whatever survives silently breaks the length constraint, which is the same class of
defect as the prose/generator drift this work exists to end.

## Validation

Three layers, each local:

1. **Per-kind self-validation** — `Range` needs `Max >= Min`, `Length` needs sane bounds.
2. **Applicability** — every constraint's kind must appear in the descriptor's allowed set. One
   rule total, replacing the per-field "this type has no charset" rules.
3. **Feasibility across siblings** — the only genuinely cross-cutting pass. `Distinct` plus
   `Range` plus `Length` is unsatisfiable when `Max - Min + 1 < LengthMax`, and that must be a
   validation error rather than a generator that cannot terminate.

Duplicate constraint kinds on one parameter are rejected.

## Custom types (Node, LinkedList)

This is the reason the catalog exists. A custom type arrives as a `Composite` descriptor whose
fields each carry their own value type and constraints, and generation recurses over them. A
`LinkedList` is a sequence descriptor over a `Node`; a `Node` is a composite of a value field and
a next reference.

Crucially, custom types add **no new constraint kinds**. They reuse `Range`, `Length`, `Distinct`
on their fields. The constraint engine never learns about them.

Two things they do need, out of scope here:

- **A materializer per language.** A `LinkedList` is a different construction in JavaScript and
  Python, so each needs a way to turn generated data into source. That belongs with
  `IBatchCodeTemplateStrategy`, which already owns per-language rendering.
- **Cycle and depth limits.** A self-referencing composite can describe an unbounded structure,
  so the descriptor needs a depth bound enforced at validation, not at generation.

## Persistence and migration

`GenerationParameterSpec` is JSON-serialized through EF value converters in three places:
`ProblemConfiguration` (`problem_generation_parameters`),
`TestCaseGenerationSpecConfiguration`, and `TestCaseGenerationJobConfiguration`. All three call
`JsonSerializer` with null options and no polymorphism.

So this change needs:

- **A discriminated converter** for the constraint hierarchy, with `Kind` persisted explicitly
  rather than inferred from shape.
- **A legacy reader.** Existing rows hold `{"Min":1,"Max":100,...}`. Reading must translate those
  flat fields into the equivalent constraint list, or every existing problem's spec becomes
  unreadable. This is the highest-risk part of the work.
- **A value comparer.** Production logs already warn that
  `TestCaseGenerationSpec.Parameters` has a value converter with no value comparer, so EF cannot
  detect changes inside the collection. Latent today because specs are immutable, worth fixing
  while the converter is being rewritten.
- **A one-time script** to rewrite stored JSON into the new shape, after which the legacy reader
  can be deleted.

Regenerating cases is safe by construction: `TestCaseGenerationSpec` is immutable and editing
constraints mints a new spec with a new seed and bumped version, so already-generated cases stay
reproducible against the spec they came from.

## Sequencing

1. Constraint model, descriptors, catalog, staged pipeline, validator rework, JSON with legacy
   read. Behavior-preserving: the same specs produce the same cases.
2. `Distinct` and `Sorted` handlers, plus the feasibility rule.
3. API and studio surface for the new kinds.
4. Data migration script, then delete the legacy reader.
5. Composite descriptors and per-language materializers for `Node` and `LinkedList`.
6. Derived constraints block on the problem page, rendered from the spec via each kind's
   `describe`.

Step 1 is the only one that touches existing behavior, so it ships and is verified before any new
predicate is added.
