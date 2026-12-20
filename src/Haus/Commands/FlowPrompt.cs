using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Commands;

/// <summary>
/// Asks for a flow step's input in the terminal, one field at a time, with the current value
/// as the answer an empty line gives.
/// </summary>
internal static class FlowPrompt
{
    private const string BooleanType = "boolean";
    private static readonly string[] NumberTypes = ["integer", "float", "number"];

    public static async Task<JsonObject> AskAsync(
        IAnsiConsole console,
        OptionsFlowStep step,
        CancellationToken cancellationToken
    )
    {
        console.WriteLine();
        console.MarkupLine($"[bold]Step {(step.StepId ?? "?").EscapeMarkup()}[/]");
        foreach (var (field, error) in Errors(step))
            console.MarkupLine($"[red]{field.EscapeMarkup()}: {error.EscapeMarkup()}[/]");

        return step.Type == "menu"
            ? new JsonObject
            {
                ["next_step_id"] = await AskMenuAsync(console, step, cancellationToken),
            }
            : await AskFieldsAsync(console, FlowForm.Parse(step.DataSchema), "", cancellationToken);
    }

    private static IEnumerable<(string Field, string Error)> Errors(OptionsFlowStep step) =>
        step.Errors is { ValueKind: JsonValueKind.Object } errors
            ? errors.EnumerateObject().Select(e => (e.Name, e.Value.ToString()))
            : [];

    private static async Task<string> AskMenuAsync(
        IAnsiConsole console,
        OptionsFlowStep step,
        CancellationToken cancellationToken
    )
    {
        var option = await new SelectionPrompt<(string Id, string Label)>()
            .Title("Choose")
            .AddChoices(ConfigFlow.MenuOptions(step))
            .UseConverter(o => (o.Label.Length > 0 ? o.Label : o.Id).EscapeMarkup())
            .ShowAsync(console, cancellationToken);
        return option.Id;
    }

    private static async Task<JsonObject> AskFieldsAsync(
        IAnsiConsole console,
        IReadOnlyList<FlowField> fields,
        string prefix,
        CancellationToken cancellationToken
    )
    {
        var input = new JsonObject();
        foreach (var field in fields.Where(f => !f.IsConstant))
        {
            var name = prefix + field.Name;
            if (field.IsSection)
                input[field.Name] = await AskFieldsAsync(
                    console,
                    field.Fields,
                    $"{name}.",
                    cancellationToken
                );
            else if (await AskFieldAsync(console, field, name, cancellationToken) is { } value)
                input[field.Name] = value;
        }
        return input;
    }

    private static Task<JsonNode?> AskFieldAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    ) =>
        field switch
        {
            { Choices.Count: > 0, Multiple: true } => AskManyAsync(
                console,
                field,
                name,
                cancellationToken
            ),
            { Choices.Count: > 0 } => AskOneAsync(console, field, name, cancellationToken),
            { Type: BooleanType } => AskBooleanAsync(console, field, name, cancellationToken),
            { Secret: true } => AskSecretAsync(console, field, name, cancellationToken),
            _ => AskTextAsync(console, field, name, cancellationToken),
        };

    private static async Task<JsonNode?> AskOneAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    )
    {
        var current = field.Current?.ToString();
        var choice = await new SelectionPrompt<FlowChoice>()
            .Title(Label(field, name))
            .AddChoices(field.Choices.OrderBy(c => c.Value != current))
            .UseConverter(c => ChoiceLabel(c, c.Value == current))
            .ShowAsync(console, cancellationToken);
        WriteChosen(console, field, name, [choice]);
        return choice.Value;
    }

    private static async Task<JsonNode?> AskManyAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    )
    {
        var current = field.Current is JsonArray list
            ? list.Select(v => v?.ToString()).ToHashSet()
            : [];
        var prompt = new MultiSelectionPrompt<FlowChoice>()
            .Title(Label(field, name))
            .NotRequired()
            .AddChoices(field.Choices)
            .UseConverter(c => ChoiceLabel(c, false));
        foreach (var choice in field.Choices.Where(c => current.Contains(c.Value)))
            prompt.Select(choice);
        var chosen = await prompt.ShowAsync(console, cancellationToken);
        WriteChosen(console, field, name, chosen);
        return new JsonArray([.. chosen.Select(c => JsonValue.Create(c.Value))]);
    }

    private static async Task<JsonNode?> AskBooleanAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    )
    {
        var current = field.Current is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        var answer = await new ConfirmationPrompt(Label(field, name))
        {
            DefaultValue = current,
        }.ShowAsync(console, cancellationToken);
        return answer;
    }

    private static async Task<JsonNode?> AskSecretAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    )
    {
        var keep = field.Current is not null;
        var prompt = new TextPrompt<string>(
            keep
                ? $"{Label(field, name)} [dim](empty keeps the current one)[/]"
                : Label(field, name)
        ).Secret();
        if (keep || !field.Required)
            prompt.AllowEmpty();
        var answer = await prompt.ShowAsync(console, cancellationToken);
        return answer.Length == 0 ? null : answer;
    }

    private static async Task<JsonNode?> AskTextAsync(
        IAnsiConsole console,
        FlowField field,
        string name,
        CancellationToken cancellationToken
    )
    {
        var current = field.Current is null ? null : FlowForm.Display(field);
        var prompt = new TextPrompt<string>(Label(field, name)).Validate(answer =>
            answer.Length == 0 || Answer(field, answer) is not null
                ? ValidationResult.Success()
                : ValidationResult.Error("[red]Enter a number[/]")
        );
        if (current is not null)
            prompt.DefaultValue(current);
        else if (!field.Required)
            prompt.AllowEmpty();
        var answer = await prompt.ShowAsync(console, cancellationToken);
        return answer.Length == 0 || answer == current ? null : Answer(field, answer);
    }

    /// <summary>
    /// The value an answer stands for. Number fields and fields whose current value is not a
    /// string take JSON, so 5 is a number and ["a"] a list. Every other field takes the text as
    /// it is. Null when a number field gets something that is not a number.
    /// </summary>
    internal static JsonNode? Answer(FlowField field, string answer)
    {
        var number = NumberTypes.Contains(field.Type);
        var typed =
            number || field.Current is JsonArray or JsonObject || IsNonString(field.Current);
        if (!typed)
            return answer;
        try
        {
            var node = JsonNode.Parse(answer);
            if (number)
                return node is JsonValue v && v.GetValueKind() == JsonValueKind.Number
                    ? node
                    : null;
            return node;
        }
        catch (JsonException)
        {
            return number ? null : answer;
        }
    }

    private static bool IsNonString(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() is not JsonValueKind.String;

    private static string Label(FlowField field, string name) =>
        field.Required ? $"[bold]{name.EscapeMarkup()}[/]" : name.EscapeMarkup();

    // A selection prompt clears itself once answered, so the answer is written out instead.
    private static void WriteChosen(
        IAnsiConsole console,
        FlowField field,
        string name,
        IEnumerable<FlowChoice> chosen
    ) =>
        console.MarkupLine(
            $"{Label(field, name)}: {string.Join(", ", chosen.Select(c => c.Label)).EscapeMarkup()}"
        );

    private static string ChoiceLabel(FlowChoice choice, bool current)
    {
        var text = choice.Label == choice.Value ? choice.Value : $"{choice.Label} ({choice.Value})";
        return current ? $"{text.EscapeMarkup()} [dim](current)[/]" : text.EscapeMarkup();
    }
}
