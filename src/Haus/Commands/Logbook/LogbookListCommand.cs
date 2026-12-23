using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Logbook;

public sealed class LogbookListCommand(IAuthService auth, IHassClient client)
    : HausCommand<LogbookListCommand.Settings>(auth)
{
    private static readonly Option<string?> EntityOption = new("--entity", "-e")
    {
        Description = "Filter to a single entity",
        HelpName = "ENTITY_ID",
    };

    private static readonly Option<string> SinceOption = TimeWindow.SinceOption();

    private static readonly Option<string?> UntilOption = TimeWindow.UntilOption();

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LogbookListCommand, Settings>(
            services,
            "list",
            "List logbook entries",
            result => new Settings
            {
                EntityId = result.GetValue(EntityOption),
                Window = new TimeWindow(
                    result.GetRequiredValue(SinceOption),
                    result.GetValue(UntilOption)
                ),
            },
            EntityOption,
            SinceOption,
            UntilOption
        );

    public sealed record Settings : HausSettings
    {
        public string? EntityId { get; init; }

        public required TimeWindow Window { get; init; }

        public override string? Validate() =>
            (EntityId is not null ? EntityKind.ValidateEntityId(EntityId) : null)
            ?? Window.Validate();
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var (startTime, endTime) = settings.Window.Resolve(DateTimeOffset.UtcNow);

        var entries = (
            await client.Logbook.ListAsync(startTime, settings.EntityId, endTime, cancellationToken)
        ).ToList();

        OutputHelper.WriteResult(
            settings,
            entries,
            humanOutput: () => WriteHumanOutput(entries),
            porcelainOutput: () => WritePorcelainOutput(entries)
        );

        return 0;
    }

    private static void WriteHumanOutput(List<LogbookEntry> entries)
    {
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No logbook entries.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Time")
            .AddColumn("Name")
            .AddColumn("Message")
            .AddColumn("Entity");

        foreach (var entry in entries)
        {
            table.AddRow(
                FormatTimeLocal(entry.When).EscapeMarkup(),
                (entry.Name ?? "").EscapeMarkup(),
                (entry.Message ?? entry.State ?? "").EscapeMarkup(),
                (entry.EntityId ?? "").EscapeMarkup()
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(entries.Count, "entry", "entries")}[/]");
    }

    private static void WritePorcelainOutput(List<LogbookEntry> entries)
    {
        OutputHelper.WriteColumns(
            ["WHEN", "ENTITY ID", "NAME", "DOMAIN", "MESSAGE"],
            entries.Select(e =>
                new[]
                {
                    FormatTimeIso(e.When),
                    e.EntityId ?? "",
                    e.Name ?? "",
                    e.Domain ?? "",
                    e.Message ?? e.State ?? "",
                }
            )
        );
    }

    private static string FormatTimeLocal(JsonElement when) =>
        TryParseTimestamp(when, out var dt)
            ? dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : when.ToString();

    private static string FormatTimeIso(JsonElement when) =>
        TryParseTimestamp(when, out var dt) ? OutputHelper.Timestamp(dt) : when.ToString();

    private static bool TryParseTimestamp(JsonElement when, out DateTimeOffset result)
    {
        if (when.ValueKind == JsonValueKind.Number)
        {
            result = DateTimeOffset.FromUnixTimeMilliseconds((long)(when.GetDouble() * 1000));
            return true;
        }
        if (
            when.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(
                when.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out result
            )
        )
            return true;
        result = default;
        return false;
    }
}
