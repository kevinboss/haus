using System.CommandLine;
using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.Commands.Automation;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Script;

public sealed class ScriptGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptGetCommand.Settings>(auth)
{
    private static readonly Argument<string> ScriptIdArgument = new("script_id")
    {
        Description = "Script entity ID (e.g. script.notify_all_phones)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ScriptGetCommand, Settings>(
            services,
            "get",
            "Get script configuration",
            result => new Settings { ScriptId = result.GetRequiredValue(ScriptIdArgument) },
            ScriptIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string ScriptId { get; init; }

        public override string? Validate() => EntityKind.Script.ValidateOptionalDomain(ScriptId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = StripPrefix(settings.ScriptId);
        ScriptConfig config;
        try
        {
            config = await client.ScriptConfig.GetAsync<ScriptConfig>(objectId, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            OutputHelper.WriteError(
                settings,
                await MissingConfigAsync(client, objectId, cancellationToken)
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            config,
            () => WriteHumanOutput(settings.ScriptId, config),
            () =>
            {
                foreach (var (key, value) in PorcelainRows(settings.ScriptId, config))
                    OutputHelper.WriteKeyValue(key, value);
            }
        );

        return 0;
    }

    /// <summary>
    /// The error for a script whose config Home Assistant did not return: not found, or not stored in
    /// scripts.yaml when the entity exists.
    /// </summary>
    internal static async Task<string> MissingConfigAsync(
        IHassClient client,
        string objectId,
        CancellationToken cancellationToken
    )
    {
        var entityId = $"{EntityKind.Script.Domain}.{objectId}";
        return await EntityKind.ExistsAsync(client, entityId, cancellationToken)
            ? EntityKind.Script.NoConfig(entityId)
            : EntityKind.Script.NotFound(entityId);
    }

    internal static string StripPrefix(string id) =>
        id.StartsWith("script.", StringComparison.OrdinalIgnoreCase) ? id["script.".Length..] : id;

    private static void WriteHumanOutput(string entityId, ScriptConfig config)
    {
        AnsiConsole.MarkupLine($"[bold]{config.Alias.EscapeMarkup()}[/]");
        if (!string.IsNullOrEmpty(config.Description))
            AnsiConsole.MarkupLine($"[dim]{config.Description.EscapeMarkup()}[/]");
        AnsiConsole.WriteLine();

        var table = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .AddColumn("Key")
            .AddColumn("Value");
        table.AddRow("[dim]Entity ID[/]", entityId.EscapeMarkup());
        table.AddRow("[dim]Mode[/]", config.Mode.ToString().ToLowerInvariant());
        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();

        WriteFields(config.Fields);
        WriteSequence(config.Sequence);
    }

    /// <summary>
    /// The script as key-value rows, with one row per field holding its description and one
    /// numbered row per action, summarized as in the human output.
    /// </summary>
    internal static IEnumerable<(string Key, string Value)> PorcelainRows(
        string entityId,
        ScriptConfig config
    )
    {
        yield return ("entity_id", entityId);
        yield return ("alias", config.Alias);
        yield return ("description", config.Description ?? "");
        yield return ("mode", config.Mode.ToString().ToLowerInvariant());
        foreach (var (name, field) in config.Fields ?? [])
            yield return ($"field.{name}", FieldDescription(field));
        foreach (
            var row in AutomationGetCommand.Numbered("action", config.Sequence, SummarizeAction)
        )
            yield return row;
    }

    private static string FieldDescription(JsonElement field) =>
        field.ValueKind == JsonValueKind.Object
        && field.TryGetProperty("description", out var d)
        && d.ValueKind == JsonValueKind.String
            ? d.GetString() ?? ""
            : "";

    private static void WriteFields(Dictionary<string, JsonElement>? fields)
    {
        if (fields is null || fields.Count == 0)
            return;

        AnsiConsole.MarkupLine("[bold]Fields[/]");
        foreach (var (name, value) in fields)
        {
            var required =
                value.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True;
            var marker = required ? " [dim](required)[/]" : "";
            AnsiConsole.MarkupLine($"  [dim]•[/] {name.EscapeMarkup()}{marker}");
        }
        AnsiConsole.WriteLine();
    }

    private static void WriteSequence(JsonElement[] sequence)
    {
        if (sequence.Length == 0)
            return;

        AnsiConsole.MarkupLine("[bold]Actions[/]");
        for (var i = 0; i < sequence.Length; i++)
            AnsiConsole.MarkupLine(
                $"  [dim]{i + 1}.[/] {SummarizeAction(sequence[i]).EscapeMarkup()}"
            );
        AnsiConsole.WriteLine();
    }

    private static string SummarizeAction(JsonElement action)
    {
        var actionName = action.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";
        var target = "";
        if (
            action.TryGetProperty("target", out var t) && t.TryGetProperty("entity_id", out var eid)
        )
            target =
                eid.ValueKind == JsonValueKind.Array
                    ? string.Join(", ", eid.EnumerateArray().Select(x => x.GetString()))
                    : eid.GetString() ?? "";

        if (!string.IsNullOrEmpty(actionName) && !string.IsNullOrEmpty(target))
            return $"{actionName} → {target}";
        if (!string.IsNullOrEmpty(actionName))
            return actionName;

        if (action.TryGetProperty("delay", out var delay))
            return $"delay: {delay}";
        if (action.TryGetProperty("choose", out _))
            return "choose";
        if (action.TryGetProperty("repeat", out _))
            return "repeat";
        if (action.TryGetProperty("if", out _))
            return "if/then";
        if (action.TryGetProperty("variables", out _))
            return "variables";
        if (action.TryGetProperty("parallel", out _))
            return "parallel";
        return "unknown action";
    }
}
