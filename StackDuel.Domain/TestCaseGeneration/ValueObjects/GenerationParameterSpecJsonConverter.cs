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

        string name =
            GenerationJson.ReadString(root, "Name")
            ?? throw new JsonException("Generation parameter is missing a name.");

        string valueType =
            GenerationJson.ReadString(root, "ValueType")
            ?? throw new JsonException("Generation parameter is missing a value type.");

        if (!TryReadConstraints(root, options, out IReadOnlyList<GenerationConstraint> constraints))
            throw new JsonException($"Generation parameter '{name}' is missing its constraints.");

        return new GenerationParameterSpec(name, valueType, constraints);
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

        if (
            !GenerationJson.TryGet(root, "Constraints", out JsonElement element)
            || element.ValueKind != JsonValueKind.Array
        )
            return false;

        constraints = JsonSerializer.Deserialize<List<GenerationConstraint>>(element.GetRawText(), options) ?? [];

        return true;
    }
}