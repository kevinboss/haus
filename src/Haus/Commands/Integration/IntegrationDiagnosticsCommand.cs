using System.CommandLine;
using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationDiagnosticsCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationDiagnosticsCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID (from `haus integration list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationDiagnosticsCommand, Settings>(
            services,
            "diagnostics",
            "Dump the integration's redacted diagnostics JSON",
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
        var entry = await IntegrationLookup.FindAsync(client, settings.EntryId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, IntegrationLookup.NotFound(settings.EntryId));
            return 1;
        }

        JsonElement diagnostics;
        try
        {
            diagnostics = await client.Integration.GetDiagnosticsAsync(
                settings.EntryId,
                cancellationToken
            );
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            OutputHelper.WriteError(
                settings,
                $"The {entry.Domain} integration has no diagnostics."
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            diagnostics,
            () => WriteHumanOutput(diagnostics),
            () => Console.WriteLine(diagnostics.GetRawText())
        );

        return 0;
    }

    private static void WriteHumanOutput(JsonElement doc)
    {
        if (doc.ValueKind != JsonValueKind.Object)
        {
            AnsiConsole.WriteLine(doc.GetRawText());
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Key")
            .AddColumn("Type")
            .AddColumn(new TableColumn("Size").RightAligned());
        foreach (var prop in doc.EnumerateObject())
        {
            var (type, size) = Describe(prop.Value);
            table.AddRow(prop.Name.EscapeMarkup(), type, size);
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            "[dim]Redacted diagnostics. Use --json for the full document (e.g. to attach to a bug report).[/]"
        );
    }

    private static (string type, string size) Describe(JsonElement e) =>
        e.ValueKind switch
        {
            JsonValueKind.Object => ("object", $"{e.EnumerateObject().Count()} keys"),
            JsonValueKind.Array => ("array", $"{e.GetArrayLength()} items"),
            JsonValueKind.String => ("string", ""),
            JsonValueKind.Number => ("number", ""),
            JsonValueKind.True or JsonValueKind.False => ("bool", ""),
            _ => ("null", ""),
        };
}
