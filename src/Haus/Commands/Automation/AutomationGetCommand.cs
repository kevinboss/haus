using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public sealed class AutomationGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<AutomationGetCommand.Settings>(auth)
{
    private static readonly Argument<string> AutomationIdArgument = new("automation_id")
    {
        Description = "Automation entity ID (e.g. automation.morning_routine)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AutomationGetCommand, Settings>(
            services,
            "get",
            "Get automation configuration",
            result => new Settings { AutomationId = result.GetRequiredValue(AutomationIdArgument) },
            AutomationIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string AutomationId { get; init; }

        public override string? Validate() => EntityKind.Automation.Validate(AutomationId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var state = await EntityKind.FindStateAsync<AutomationState>(
            client,
            settings.AutomationId,
            cancellationToken
        );
        if (state is null)
        {
            OutputHelper.WriteError(
                settings,
                EntityKind.Automation.NotFound(settings.AutomationId)
            );
            return 1;
        }
        if (state.Attributes.Id is null)
        {
            OutputHelper.WriteError(
                settings,
                EntityKind.Automation.NoConfig(settings.AutomationId)
            );
            return 1;
        }

        var config = await client.AutomationConfig.GetAsync<AutomationConfig>(
            state.Attributes.Id,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            config,
            () => WriteHumanOutput(settings.AutomationId, state, config),
            () =>
            {
                foreach (var (key, value) in PorcelainRows(settings.AutomationId, state, config))
                    OutputHelper.WriteKeyValue(key, value);
            }
        );

        return 0;
    }

    private static void WriteHumanOutput(
        string entityId,
        AutomationState state,
        AutomationConfig config
    )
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
        table.AddRow("[dim]State[/]", state.State == "on" ? "[green]on[/]" : "[red]off[/]");
        table.AddRow("[dim]Mode[/]", config.Mode.ToString().ToLowerInvariant());
        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();

        WriteList("Triggers", config.Triggers, AutomationSummarizer.SummarizeTrigger);
        WriteList("Conditions", config.Conditions, AutomationSummarizer.SummarizeCondition);
        WriteList("Actions", config.Actions, AutomationSummarizer.SummarizeAction);
    }

    /// <summary>
    /// The automation as key-value rows, with one numbered row per trigger, condition and
    /// action, summarized as in the human output.
    /// </summary>
    internal static IEnumerable<(string Key, string Value)> PorcelainRows(
        string entityId,
        AutomationState state,
        AutomationConfig config
    )
    {
        yield return ("entity_id", entityId);
        yield return ("config_id", config.Id ?? state.Attributes.Id ?? "");
        yield return ("alias", config.Alias);
        yield return ("description", config.Description ?? "");
        yield return ("state", state.State);
        yield return ("mode", config.Mode.ToString().ToLowerInvariant());
        foreach (
            var row in Numbered("trigger", config.Triggers, AutomationSummarizer.SummarizeTrigger)
        )
            yield return row;
        foreach (
            var row in Numbered(
                "condition",
                config.Conditions,
                AutomationSummarizer.SummarizeCondition
            )
        )
            yield return row;
        foreach (
            var row in Numbered("action", config.Actions, AutomationSummarizer.SummarizeAction)
        )
            yield return row;
    }

    internal static IEnumerable<(string Key, string Value)> Numbered(
        string key,
        JsonElement[]? items,
        Func<JsonElement, string> summarize
    ) => (items ?? []).Select((item, i) => ($"{key}.{i + 1}", summarize(item)));

    private static void WriteList(
        string heading,
        JsonElement[]? items,
        Func<JsonElement, string> summarize
    )
    {
        if (items is null || items.Length == 0)
            return;
        AnsiConsole.MarkupLine($"[bold]{heading}[/]");
        for (var i = 0; i < items.Length; i++)
            AnsiConsole.MarkupLine($"  [dim]{i + 1}.[/] {summarize(items[i]).EscapeMarkup()}");
        AnsiConsole.WriteLine();
    }
}
