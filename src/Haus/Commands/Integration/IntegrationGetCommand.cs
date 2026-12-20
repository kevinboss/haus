using System.ComponentModel;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Integration;

public sealed class IntegrationGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationGetCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<entry_id>")]
        [Description("Config entry ID (from `haus integration list`)")]
        public required string EntryId { get; init; }

        [CommandOption("--step <STEP_ID>")]
        [Description(
            "Show a later step of a multi-step options flow. The steps before it are submitted with --data/--step-data and current values, and nothing is saved"
        )]
        public string? Step { get; init; }

        [CommandOption("--data <JSON>")]
        [Description("Input for the first step, used on the way to --step")]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read the first step's input from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        [CommandOption("--step-data <STEP=JSON>")]
        [Description("Input for one step on the way to --step, by step ID (repeatable)")]
        public string[] StepData { get; init; } = [];

        public override ValidationResult Validate()
        {
            if (Step is null && (Data is not null || FromFile is not null || StepData.Length > 0))
                return ValidationResult.Error("--data, --from-file and --step-data need --step.");
            return StepInputs.Validate(StepData) is { } error
                ? ValidationResult.Error(error)
                : JsonInput.ValidateOptional(Data, FromFile);
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var entries = await client.Integration.ListAsync(cancellationToken);
        var entry = entries.FirstOrDefault(e =>
            string.Equals(e.EntryId, settings.EntryId, StringComparison.Ordinal)
        );
        if (entry is null)
        {
            OutputHelper.WriteError(settings, $"Config entry not found: {settings.EntryId}");
            return 1;
        }

        var schema = entry.SupportsOptions
            ? await OptionsStepAsync(settings, cancellationToken)
            : null;

        var submitHint = settings.Step is null
            ? $"Submit with: haus integration configure {entry.EntryId} --data '{{...}}'"
            : $"Submit with: haus integration configure {entry.EntryId} --step-data {settings.Step}='{{...}}'";

        OutputHelper.WriteResult(
            settings,
            new { entry, schema = schema is null ? null : ConfigFlow.Masked(schema) },
            humanOutput: () => WriteHuman(entry, schema, submitHint),
            porcelainOutput: () => WritePorcelain(entry, schema)
        );

        return 0;
    }

    private async Task<OptionsFlowStep?> OptionsStepAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var walker = new OptionsFlowWalker(client.Integration);
        if (settings.Step is not null)
        {
            var inputs = StepInputs.Parse(
                TextInput.Resolve(settings.Data, settings.FromFile),
                settings.StepData
            );
            var walk = await walker.WalkToAsync(
                settings.EntryId,
                inputs,
                settings.Step,
                cancellationToken
            );
            return walk.Step.StepId == settings.Step
                ? walk.Step
                : throw new InvalidOperationException(
                    $"The flow ended at {walk.Step.Type} after {OptionsFlowWalker.Path(walk.Steps)} "
                        + $"without reaching '{settings.Step}'."
                );
        }

        try
        {
            return await walker.FirstStepAsync(settings.EntryId, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            // An entry can claim options support and still fail to start the flow; the entry
            // itself is still worth showing.
            return null;
        }
    }

    private static void WriteHuman(ConfigEntry e, OptionsFlowStep? schema, string submitHint)
    {
        AnsiConsole.MarkupLine(
            $"[bold]{e.Title.EscapeMarkup()}[/] [dim]({e.Domain.EscapeMarkup()})[/]"
        );
        AnsiConsole.WriteLine();

        var meta = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .AddColumn("Key")
            .AddColumn("Value");
        meta.AddRow("[dim]Entry ID[/]", e.EntryId.EscapeMarkup());
        meta.AddRow("[dim]State[/]", e.State?.EscapeMarkup() ?? "");
        meta.AddRow("[dim]Source[/]", e.Source?.EscapeMarkup() ?? "");
        meta.AddRow("[dim]Supports options[/]", e.SupportsOptions ? "yes" : "no");
        meta.AddRow(
            "[dim]Disabled[/]",
            e.DisabledBy is null ? "no" : $"yes ({e.DisabledBy.EscapeMarkup()})"
        );
        if (e.Reason is not null)
            meta.AddRow("[dim]Reason[/]", e.Reason.EscapeMarkup());
        AnsiConsole.Write(meta);

        if (schema is null || schema.Type is not ("form" or "menu"))
        {
            if (e.SupportsOptions)
                AnsiConsole.MarkupLine("\n[dim]No options schema returned.[/]");
            return;
        }

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine(
            $"[bold]Options[/] [dim](step: {schema.StepId?.EscapeMarkup() ?? "init"})[/]"
        );
        ConfigFlow.WriteInspectBody(schema, submitHint);
    }

    private static void WritePorcelain(ConfigEntry e, OptionsFlowStep? schema)
    {
        OutputHelper.WriteKeyValue("entry_id", e.EntryId);
        OutputHelper.WriteKeyValue("domain", e.Domain);
        OutputHelper.WriteKeyValue("title", e.Title);
        OutputHelper.WriteKeyValue("state", e.State ?? "");
        OutputHelper.WriteKeyValue("source", e.Source ?? "");
        OutputHelper.WriteKeyValue("supports_options", e.SupportsOptions ? "yes" : "no");
        OutputHelper.WriteKeyValue("disabled_by", e.DisabledBy ?? "");

        if (schema is null || schema.Type is not ("form" or "menu"))
            return;

        Console.WriteLine();
        ConfigFlow.WritePorcelainInspect(schema);
    }
}
