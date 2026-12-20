using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Haus.Commands;

/// <summary>
/// One field of a data-entry flow step, as Home Assistant serializes it in <c>data_schema</c>.
/// A section (<c>expandable</c>) has its own fields, and its values are submitted as a nested
/// object under its name.
/// </summary>
internal sealed record FlowField(
    string Name,
    string Type,
    bool Required,
    JsonNode? Current,
    bool Secret,
    IReadOnlyList<FlowField> Fields
)
{
    public bool IsSection => Type == FlowForm.SectionType;
}

internal sealed record FilledForm(JsonObject Values, IReadOnlyList<string> UnknownFields);

/// <summary>
/// Reads a flow step's fields and fills in the values a caller leaves out, so a submission only
/// has to name the fields that change.
/// </summary>
internal static partial class FlowForm
{
    public const string SectionType = "expandable";
    public const string Masked = "••••••";

    private const string PasswordType = "password";

    public static IReadOnlyList<FlowField> Parse(JsonElement? dataSchema) =>
        dataSchema is { ValueKind: JsonValueKind.Array } fields
            ? fields.EnumerateArray().Select(ParseField).ToList()
            : [];

    private static FlowField ParseField(JsonElement field)
    {
        var name = field.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        var type = TypeOf(field);
        var required =
            field.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
        var children =
            type == SectionType && field.TryGetProperty("schema", out var s) ? Parse(s) : [];
        return new FlowField(
            name,
            type,
            required,
            CurrentValue(field),
            IsSecret(field, name),
            children
        );
    }

    private static string TypeOf(JsonElement field)
    {
        if (field.TryGetProperty("type", out var t) && t.GetString() is { Length: > 0 } type)
            return type;
        return
            field.TryGetProperty("selector", out var selector)
            && selector.ValueKind == JsonValueKind.Object
            ? selector.EnumerateObject().Select(p => p.Name).FirstOrDefault() ?? ""
            : "";
    }

    // The frontend shows suggested_value over default, and options flows put the current
    // setting in one of the two.
    private static JsonNode? CurrentValue(JsonElement field)
    {
        if (
            field.TryGetProperty("description", out var description)
            && description.ValueKind == JsonValueKind.Object
            && description.TryGetProperty("suggested_value", out var suggested)
        )
            return JsonNode.Parse(suggested.GetRawText());
        return field.TryGetProperty("default", out var d) ? JsonNode.Parse(d.GetRawText()) : null;
    }

    private static bool IsSecret(JsonElement field, string name)
    {
        if (
            field.TryGetProperty("selector", out var selector)
            && selector.ValueKind == JsonValueKind.Object
            && selector.TryGetProperty("text", out var text)
            && text.ValueKind == JsonValueKind.Object
            && text.TryGetProperty("type", out var textType)
            && textType.GetString() == PasswordType
        )
            return true;
        return IsSecretName(name);
    }

    /// <summary>Whether a field's name says it holds a secret, such as access_code or api_key.</summary>
    public static bool IsSecretName(string name) => SecretName().IsMatch(name);

    [GeneratedRegex("(^|_)(password|passwd|token|secret|key|code|email)($|_)")]
    private static partial Regex SecretName();

    /// <summary>
    /// The values to submit: the caller's where given, the current value otherwise, with
    /// sections filled the same way. Names the caller gave that the step has no field for come
    /// back in UnknownFields, those inside a section as section.field.
    /// </summary>
    public static FilledForm Fill(IReadOnlyList<FlowField> fields, JsonObject? input)
    {
        var values = new JsonObject();
        var unknown = new List<string>();
        foreach (var field in fields)
        {
            if (field.IsSection)
            {
                var nested = Fill(field.Fields, input?[field.Name] as JsonObject);
                values[field.Name] = nested.Values;
                unknown.AddRange(nested.UnknownFields.Select(u => $"{field.Name}.{u}"));
            }
            else if (input is not null && input.ContainsKey(field.Name))
                values[field.Name] = input[field.Name]?.DeepClone();
            else if (field.Current is not null)
                values[field.Name] = field.Current.DeepClone();
        }

        if (input is not null)
            unknown.AddRange(input.Select(p => p.Key).Where(key => fields.All(f => f.Name != key)));
        return new FilledForm(values, unknown);
    }

    /// <summary>The field's current value for display, with a secret string masked.</summary>
    public static string Display(FlowField field) =>
        field.Current switch
        {
            null => "",
            JsonValue v when v.TryGetValue<string>(out var s) => field.Secret && s.Length > 0
                ? Masked
                : s,
            var node => node.ToJsonString(),
        };

    /// <summary>Every field, with section fields as section.field, in schema order.</summary>
    public static IEnumerable<(string Name, FlowField Field)> Flatten(
        IReadOnlyList<FlowField> fields
    ) =>
        fields.SelectMany(f =>
            f.IsSection
                ? Flatten(f.Fields).Select(c => ($"{f.Name}.{c.Name}", c.Field))
                : [(f.Name, f)]
        );

    /// <summary>
    /// A copy of the schema with the current string values of secret fields masked, for JSON
    /// output.
    /// </summary>
    public static JsonElement? MaskSecrets(JsonElement? dataSchema)
    {
        if (dataSchema is not { ValueKind: JsonValueKind.Array } schema)
            return dataSchema;
        var node = JsonNode.Parse(schema.GetRawText())!.AsArray();
        MaskFields(node);
        return JsonSerializer.SerializeToElement(node);
    }

    private static void MaskString(JsonObject owner, string key)
    {
        if (owner[key] is JsonValue value && value.TryGetValue<string>(out var s) && s.Length > 0)
            owner[key] = Masked;
    }

    private static void MaskFields(JsonArray fields)
    {
        foreach (var field in fields.OfType<JsonObject>())
        {
            var element = JsonSerializer.SerializeToElement(field);
            var name = field["name"]?.GetValue<string>() ?? "";
            if (field["schema"] is JsonArray children)
                MaskFields(children);
            else if (IsSecret(element, name))
            {
                MaskString(field, "default");
                if (field["description"] is JsonObject description)
                    MaskString(description, "suggested_value");
            }
        }
    }
}
