using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationGetCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID (from `haus integration list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationGetCommand, Settings>(
            services,
            "get",
            "Show config entry details and its options schema",
            result => new Settings { EntryId = result.GetRequiredValue(EntryIdArgument) },
            EntryIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntryId { get; init; }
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
            ? await FirstStepAsync(settings.EntryId, cancellationToken)
            : null;

        var submitHint =
            $"Submit with: haus integration configure {entry.EntryId} --data '{{...}}'";
        if (schema?.LastStep != true)
            submitHint +=
                $"\nMore steps may follow. In a terminal, `haus integration configure {entry.EntryId}` asks for each field, and --start goes one step per call.";

        OutputHelper.WriteResult(
            settings,
            new { entry, schema = schema is null ? null : ConfigFlow.Masked(schema) },
            humanOutput: () => WriteHuman(entry, schema, submitHint),
            porcelainOutput: () => WritePorcelain(entry, schema)
        );

        return 0;
    }

    private async Task<OptionsFlowStep?> FirstStepAsync(
        string entryId,
        CancellationToken cancellationToken
    )
    {
        var walker = new OptionsFlowWalker(client.Integration);
        try
        {
            return await walker.FirstStepAsync(entryId, cancellationToken);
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
