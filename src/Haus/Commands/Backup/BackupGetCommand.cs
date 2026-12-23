using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Backup;

public sealed class BackupGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<BackupGetCommand.Settings>(auth)
{
    private static readonly Argument<string> BackupIdArgument = new("backup_id")
    {
        Description = "Backup ID (from `haus backup list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<BackupGetCommand, Settings>(
            services,
            "get",
            "Show backup manifest details",
            result => new Settings { BackupId = result.GetRequiredValue(BackupIdArgument) },
            BackupIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string BackupId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Backup.GetAsync(settings.BackupId, cancellationToken) is not { } doc)
        {
            OutputHelper.WriteError(settings, BackupNotFound(settings.BackupId));
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            doc,
            () => WriteHumanOutput(doc),
            () => WritePorcelainOutput(doc)
        );

        return 0;
    }

    private static void WriteHumanOutput(JsonElement doc)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Property")
            .AddColumn("Value");
        void Row(string label, string key)
        {
            if (doc.TryGetProperty(key, out var v) && v.ValueKind is not JsonValueKind.Null)
            {
                var display = v.ValueKind switch
                {
                    JsonValueKind.True => "yes",
                    JsonValueKind.False => "no",
                    _ => v.ToString(),
                };
                table.AddRow($"[dim]{label}[/]", display.EscapeMarkup());
            }
        }

        Row("Backup ID", "backup_id");
        Row("Name", "name");
        if (doc.TryGetProperty("date", out var date) && date.ValueKind == JsonValueKind.String)
            table.AddRow(
                "[dim]Date[/]",
                OutputHelper.FormatTimestamp(date.GetString()).EscapeMarkup()
            );
        Row("HA Version", "homeassistant_version");
        Row("HA Included", "homeassistant_included");
        Row("Database Included", "database_included");
        if (doc.TryGetProperty("addons", out var a) && a.ValueKind == JsonValueKind.Array)
            table.AddRow(
                "[dim]Add-ons[/]",
                a.GetArrayLength().ToString(CultureInfo.CurrentCulture)
            );
        if (doc.TryGetProperty("folders", out var f) && f.ValueKind == JsonValueKind.Array)
            table.AddRow(
                "[dim]Folders[/]",
                string.Join(", ", f.EnumerateArray().Select(x => x.GetString())).EscapeMarkup()
            );
        if (doc.TryGetProperty("agents", out var ag) && ag.ValueKind == JsonValueKind.Object)
            table.AddRow(
                "[dim]Agents[/]",
                string.Join(", ", ag.EnumerateObject().Select(p => p.Name)).EscapeMarkup()
            );

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[dim]Use --json for the full manifest.[/]");
    }

    private static void WritePorcelainOutput(JsonElement doc)
    {
        void Kv(string key)
        {
            if (doc.TryGetProperty(key, out var v) && v.ValueKind is not JsonValueKind.Null)
                OutputHelper.WriteKeyValue(key, v.ToString());
        }

        foreach (
            var key in new[]
            {
                "backup_id",
                "name",
                "date",
                "homeassistant_version",
                "homeassistant_included",
                "database_included",
            }
        )
            Kv(key);
    }

    internal static string BackupNotFound(string backupId) =>
        $"Backup not found: {backupId}. Run `haus backup list` to see them.";
}
