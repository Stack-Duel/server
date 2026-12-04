using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackDuel.Domain.TestCaseGeneration.ValueObjects;

internal static class GenerationJson
{
    public static bool TryGet(JsonElement root, string propertyName, out JsonElement element) =>
        root.TryGetProperty(propertyName, out element)
        || root.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(propertyName), out element);

    public static string? ReadString(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    public static double? ReadDouble(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Number
            ? element.GetDouble()
            : null;

    public static int? ReadInt(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Number
            ? element.GetInt32()
            : null;
}

public sealed class GenerationConstraintJsonConverter : JsonConverter<GenerationConstraint>
{
    private const string Ascending = "ascending";
    private const string Descending = "descending";

    public override GenerationConstraint Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;

        string kind =
            GenerationJson.ReadString(root, "Kind") ?? throw new JsonException("Constraint is missing its kind.");

        return kind switch
        {
            GenerationConstraintKinds.Range => new RangeConstraint(
                GenerationJson.ReadDouble(root, "Min"),
                GenerationJson.ReadDouble(root, "Max")
            ),
            GenerationConstraintKinds.Length => new LengthConstraint(
                GenerationJson.ReadInt(root, "Min"),
                GenerationJson.ReadInt(root, "Max")
            ),
            GenerationConstraintKinds.Charset => new CharsetConstraint(GenerationJson.ReadString(root, "Chars")),
            GenerationConstraintKinds.Distinct => new DistinctConstraint(),
            GenerationConstraintKinds.Sorted => new SortedConstraint(
                ReadDirection(GenerationJson.ReadString(root, "Direction"))
            ),
            _ => throw new JsonException($"Unknown generation constraint kind '{kind}'."),
        };
    }

    public override void Write(Utf8JsonWriter writer, GenerationConstraint value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("Kind", value.Kind);

        switch (value)
        {
            case RangeConstraint range:
                WriteNullableDouble(writer, "Min", range.Min);
                WriteNullableDouble(writer, "Max", range.Max);
                break;

            case LengthConstraint length:
                WriteNullableInt(writer, "Min", length.Min);
                WriteNullableInt(writer, "Max", length.Max);
                break;

            case CharsetConstraint charset:
                writer.WriteString("Chars", charset.Chars);
                break;

            case DistinctConstraint:
                break;

            case SortedConstraint sorted:
                writer.WriteString(
                    "Direction",
                    sorted.Direction == SortDirection.Descending ? Descending : Ascending
                );
                break;

            default:
                throw new JsonException($"Unknown generation constraint type '{value.GetType().Name}'.");
        }

        writer.WriteEndObject();
    }

    private static SortDirection ReadDirection(string? direction) =>
        string.Equals(direction, Descending, StringComparison.OrdinalIgnoreCase)
            ? SortDirection.Descending
            : SortDirection.Ascending;

    private static void WriteNullableDouble(Utf8JsonWriter writer, string propertyName, double? value)
    {
        if (value.HasValue)
            writer.WriteNumber(propertyName, value.Value);
        else
            writer.WriteNull(propertyName);
    }

    private static void WriteNullableInt(Utf8JsonWriter writer, string propertyName, int? value)
    {
        if (value.HasValue)
            writer.WriteNumber(propertyName, value.Value);
        else
            writer.WriteNull(propertyName);
    }
}
