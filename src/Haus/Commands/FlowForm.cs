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

    public bool IsConstant => Type == FlowForm.ConstantType;

    /// <summary>The values a select field offers; empty for every other field.</summary>
    public IReadOnlyList<FlowChoice> Choices { get; init; } = [];

    /// <summary>Whether a select field takes a list of its choices.</summary>
    public bool Multiple { get; init; }
}

internal sealed record FlowChoice(string Value, string Label);

internal sealed record FilledForm(JsonObject Values, IReadOnlyList<string> UnknownFields);

/// <summary>
/// Reads a flow step's fields and fills in the values a caller leaves out, so a submission only
/// has to name the fields that change.
/// </summary>
internal static partial class FlowForm
{
    public const string SectionType = "expandable";
    public const string ConstantType = "constant";
    public const string Masked = "••••••";

    private const string PasswordType = "password";
    private const string SelectType = "select";
    private const string MultiSelectType = "multi_select";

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
        var (choices, multiple) = ChoicesOf(field, type);
        return new FlowField(
            name,
            type,
            required,
            CurrentValue(field, type),
            IsSecret(field, name),
            children
        )
        {
            Choices = choices,
            Multiple = multiple,
        };
    }

    // A voluptuous vol.In or cv.multi_select comes as type select or multi_select with options
    // as [value, label] pairs or a value-to-label object. A select selector lists strings or
    // {value, label} objects.
    private static (IReadOnlyList<FlowChoice> Choices, bool Multiple) ChoicesOf(
        JsonElement field,
        string type
    )
    {
        if (type is SelectType or MultiSelectType && field.TryGetProperty("options", out var o))
            return (Choices(o), type == MultiSelectType);
        if (
            field.TryGetProperty("selector", out var selector)
            && selector.ValueKind == JsonValueKind.Object
            && selector.TryGetProperty(SelectType, out var select)
            && select.ValueKind == JsonValueKind.Object
            && select.TryGetProperty("options", out var options)
        )
            return (
                Choices(options),
                select.TryGetProperty("multiple", out var m) && m.ValueKind == JsonValueKind.True
            );
        return ([], false);
    }

    private static List<FlowChoice> Choices(JsonElement options) =>
        options.ValueKind switch
        {
            JsonValueKind.Object => options
                .EnumerateObject()
                .Select(p => new FlowChoice(p.Name, p.Value.ToString()))
                .ToList(),
            JsonValueKind.Array => options.EnumerateArray().Select(Choice).ToList(),
            _ => [],
        };

    private static FlowChoice Choice(JsonElement option) =>
        option.ValueKind switch
        {
            JsonValueKind.Array when option.GetArrayLength() == 2 => new(
                option[0].ToString(),
                option[1].ToString()
            ),
            JsonValueKind.Object when option.TryGetProperty("value", out var v) => new(
                v.ToString(),
                option.TryGetProperty("label", out var l) ? l.ToString() : v.ToString()
            ),
            _ => new(option.ToString(), option.ToString()),
        };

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
    // setting in one of the two. A constant field must be submitted with its fixed value.
    private static JsonNode? CurrentValue(JsonElement field, string type)
    {
        if (type == ConstantType && field.TryGetProperty("value", out var constant))
            return JsonNode.Parse(constant.GetRawText());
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

    [GeneratedRegex(
        "(^|_)(password|passwd|token|secret|pin|api_key|access_key|private_key|auth_key|access_code|auth_code)($|_)"
    )]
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

    /// <summary>The --data placeholder to show for a step.</summary>
    public static string DataExample(IReadOnlyList<FlowField> fields)
    {
        if (fields.Count == 0)
            return "{}";

        var entries = fields
            .Where(f => !f.IsSection && f.Required && f.Current is null)
            .Select(f => $"\"{f.Name}\": ...")
            .ToList();

        if (fields.FirstOrDefault(f => f.IsSection && f.Fields.Count > 0) is { } section)
            entries.Add($"\"{section.Name}\": {{\"{section.Fields[0].Name}\": ...}}");

        return entries.Count > 0 ? $"{{{string.Join(", ", entries)}}}" : "{...}";
    }

    /// <summary>The fields of a step as a list, each section followed by its fields in parentheses.</summary>
    public static string Describe(IReadOnlyList<FlowField> fields) =>
        string.Join(
            ", ",
            fields.Select(f =>
                f.IsSection
                    ? $"{f.Name} ({string.Join(", ", f.Fields.Select(c => c.Name))})"
                    : f.Name
            )
        );

    /// <summary>
    /// The error for names a step has no field for. A section field given as section.field
    /// gets a nested JSON example instead of the list of fields.
    /// </summary>
    public static string UnknownFields(
        string? stepId,
        IReadOnlyList<FlowField> fields,
        IReadOnlyList<string> unknown
    )
    {
        var start = $"Step '{stepId}' has no field {string.Join(", ", unknown)}. ";
        var dotted = unknown
            .Select(name => name.Split('.', 2))
            .FirstOrDefault(parts =>
                parts.Length == 2
                && fields.Any(f =>
                    f.IsSection && f.Name == parts[0] && f.Fields.Any(c => c.Name == parts[1])
                )
            );
        return dotted is null
            ? $"{start}Its fields: {Describe(fields)}."
            : $"{start}Fields in a section go inside it: {SectionExample(dotted[0], dotted[1])}.";
    }

    private static string SectionExample(string section, string field) =>
        $"{{\"{section}\": {{\"{field}\": ...}}}}";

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
