using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackDuel.Domain.TestCaseGeneration.ValueObjects;

public sealed class GenerationParameterSpecJsonConverter : JsonConverter<GenerationParameterSpec>
{
    public override GenerationParameterSpec Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;

        string name = ReadString(root, "Name") ?? throw new JsonException("Generation parameter is missing a name.");
        string valueType =
            ReadString(root, "ValueType") ?? throw new JsonException("Generation parameter is missing a value type.");

        if (TryReadConstraints(root, options, out IReadOnlyList<GenerationConstraint> constraints))
            return new GenerationParameterSpec(name, valueType, constraints);

        return new GenerationParameterSpec(
            name,
            valueType,
            ReadDouble(root, "Min"),
            ReadDouble(root, "Max"),
            ReadInt(root, "LengthMin"),
            ReadInt(root, "LengthMax"),
            ReadString(root, "Charset")
        );
    }

    public override void Write(Utf8JsonWriter writer, GenerationParameterSpec value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("Name", value.Name);
        writer.WriteString("ValueType", value.ValueType);
        writer.WritePropertyName("Constraints");
        JsonSerializer.Serialize(writer, value.Constraints, options);
        writer.WriteEndObject();
    }

    private static bool TryReadConstraints(
        JsonElement root,
        JsonSerializerOptions options,
        out IReadOnlyList<GenerationConstraint> constraints
    )
    {
        constraints = [];

        if (!TryGet(root, "Constraints", out JsonElement element) || element.ValueKind != JsonValueKind.Array)
            return false;

        constraints =
            JsonSerializer.Deserialize<List<GenerationConstraint>>(element.GetRawText(), options) ?? [];

        return true;
    }

    private static bool TryGet(JsonElement root, string propertyName, out JsonElement element) =>
        root.TryGetProperty(propertyName, out element)
        || root.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(propertyName), out element);

    private static string? ReadString(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    private static double? ReadDouble(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Number
            ? element.GetDouble()
            : null;

    private static int? ReadInt(JsonElement root, string propertyName) =>
        TryGet(root, propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Number
            ? element.GetInt32()
            : null;
}