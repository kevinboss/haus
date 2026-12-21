namespace Haus.Commands.Helper;

internal enum HelperKind
{
    Boolean,
    Text,
    Number,
    Select,
    Datetime,
    Counter,
    Timer,
}

internal static class HelperKinds
{
    private const string Hint = "Run `haus helper list` to see them.";

    public static string? Validate(string entityId) =>
        EntityKind.ValidateEntityId(entityId)
        ?? (
            FromDomain(entityId.Split('.', 2)[0]) is null
                ? $"{entityId} is not a helper. {Hint}"
                : null
        );

    public static string NotFound(string entityId) => $"Helper not found: {entityId}. {Hint}";

    public static string Domain(this HelperKind kind) =>
        kind switch
        {
            HelperKind.Boolean => "input_boolean",
            HelperKind.Text => "input_text",
            HelperKind.Number => "input_number",
            HelperKind.Select => "input_select",
            HelperKind.Datetime => "input_datetime",
            HelperKind.Counter => "counter",
            HelperKind.Timer => "timer",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

    public static HelperKind? FromDomain(string domain) =>
        domain switch
        {
            "input_boolean" => HelperKind.Boolean,
            "input_text" => HelperKind.Text,
            "input_number" => HelperKind.Number,
            "input_select" => HelperKind.Select,
            "input_datetime" => HelperKind.Datetime,
            "counter" => HelperKind.Counter,
            "timer" => HelperKind.Timer,
            _ => null,
        };
}
