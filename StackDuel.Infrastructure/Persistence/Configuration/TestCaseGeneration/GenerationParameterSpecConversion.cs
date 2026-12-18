using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;
using System.Text.Json;

namespace StackDuel.Infrastructure.Persistence.Configuration.TestCaseGeneration;

internal static class GenerationParameterSpecConversion
{
    public static ValueConverter<IReadOnlyList<GenerationParameterSpec>, string> Converter { get; } =
        new(parameters => Serialize(parameters), json => Deserialize(json));

    /// <summary>
    /// Compares and snapshots through the stored JSON. A spec is a record holding a constraint
    /// list, so its generated equality compares that list by reference — without this, EF cannot
    /// see an edit made inside the collection.
    /// </summary>
    public static ValueComparer<IReadOnlyList<GenerationParameterSpec>> Comparer { get; } =
        new(
            (left, right) => Serialize(left) == Serialize(right),
            parameters => Serialize(parameters).GetHashCode(StringComparison.Ordinal),
            parameters => Deserialize(Serialize(parameters))
        );

    private static string Serialize(IReadOnlyList<GenerationParameterSpec>? parameters) =>
        JsonSerializer.Serialize(parameters ?? [], (JsonSerializerOptions?)null);

    private static IReadOnlyList<GenerationParameterSpec> Deserialize(string json) =>
        JsonSerializer.Deserialize<IReadOnlyList<GenerationParameterSpec>>(json, (JsonSerializerOptions?)null) ?? [];
}