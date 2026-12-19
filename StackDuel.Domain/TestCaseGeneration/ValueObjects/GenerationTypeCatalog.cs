namespace StackDuel.Domain.TestCaseGeneration.ValueObjects;

public enum GenerationTypeKind
{
    Scalar = 1,
    Text = 2,
    Sequence = 3,
    Composite = 4,
}

public sealed record GenerationTypeDescriptor(
    string Name,
    GenerationTypeKind Kind,
    IReadOnlySet<string> AllowedConstraintKinds,
    IReadOnlySet<string>? ImpliedConstraintKinds = null,
    bool RequiresMaterialization = false
)
{
    public bool Allows(string constraintKind) => AllowedConstraintKinds.Contains(constraintKind);

    public bool Implies(string constraintKind) => ImpliedConstraintKinds?.Contains(constraintKind) == true;
}

public static class GenerationTypeCatalog
{
    private static readonly IReadOnlySet<string> NumericScalarConstraints = Set(GenerationConstraintKinds.Range);

    private static readonly IReadOnlySet<string> NoConstraints = Set();

    private static readonly IReadOnlySet<string> DistinctOnly = Set(GenerationConstraintKinds.Distinct);

    private static readonly IReadOnlySet<string> SearchTreeConstraints = Set(
        GenerationConstraintKinds.Range,
        GenerationConstraintKinds.Length
    );

    private static readonly IReadOnlySet<string> TextConstraints = Set(
        GenerationConstraintKinds.Length,
        GenerationConstraintKinds.Charset
    );

    private static readonly IReadOnlySet<string> NumericSequenceConstraints = Set(
        GenerationConstraintKinds.Range,
        GenerationConstraintKinds.Length,
        GenerationConstraintKinds.Distinct,
        GenerationConstraintKinds.Sorted
    );

    private static readonly Dictionary<string, GenerationTypeDescriptor> Descriptors = new(StringComparer.Ordinal)
    {
        [GenerationValueTypes.Integer] = new(
            GenerationValueTypes.Integer,
            GenerationTypeKind.Scalar,
            NumericScalarConstraints
        ),
        [GenerationValueTypes.Double] = new(
            GenerationValueTypes.Double,
            GenerationTypeKind.Scalar,
            NumericScalarConstraints
        ),
        [GenerationValueTypes.Boolean] = new(GenerationValueTypes.Boolean, GenerationTypeKind.Scalar, NoConstraints),
        [GenerationValueTypes.String] = new(GenerationValueTypes.String, GenerationTypeKind.Text, TextConstraints),
        [GenerationValueTypes.IntegerArray] = new(
            GenerationValueTypes.IntegerArray,
            GenerationTypeKind.Sequence,
            NumericSequenceConstraints
        ),
        [GenerationValueTypes.LinkedList] = new(
            GenerationValueTypes.LinkedList,
            GenerationTypeKind.Sequence,
            NumericSequenceConstraints,
            RequiresMaterialization: true
        ),
        [GenerationValueTypes.BinarySearchTree] = new(
            GenerationValueTypes.BinarySearchTree,
            GenerationTypeKind.Sequence,
            SearchTreeConstraints,
            DistinctOnly,
            RequiresMaterialization: true
        ),
    };

    public static IReadOnlyCollection<GenerationTypeDescriptor> All => Descriptors.Values;

    public static GenerationTypeDescriptor? Find(string? valueType) =>
        !string.IsNullOrWhiteSpace(valueType) && Descriptors.TryGetValue(valueType, out GenerationTypeDescriptor? found)
            ? found
            : null;

    public static bool Allows(string? valueType, string constraintKind) => Find(valueType)?.Allows(constraintKind) == true;

    public static bool Implies(string? valueType, string constraintKind) =>
        Find(valueType)?.Implies(constraintKind) == true;

    public static bool RequiresMaterialization(string? valueType) =>
        Find(valueType)?.RequiresMaterialization == true;

    private static HashSet<string> Set(params string[] kinds) => new HashSet<string>(kinds, StringComparer.Ordinal);
}