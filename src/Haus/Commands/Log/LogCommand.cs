using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Log;

public sealed class LogCommand(IAuthService auth, IHassClient client)
    : HausCommand<LogCommand.Settings>(auth)
{
    private static readonly string[] Levels = ["debug", "info", "warning", "error", "critical"];

    private static readonly Option<int?> LimitOption = new("--limit", "-n")
    {
        Description = "Show only the most recent N entries",
        HelpName = "COUNT",
    };

    private static readonly Option<string?> LevelOption = new("--level", "-l")
    {
        Description = "Filter by level (debug, info, warning, error, critical)",
        HelpName = "LEVEL",
    };

    private static readonly Option<bool> WithTraceOption = new("--with-trace")
    {
        Description = "Include exception stack traces",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LogCommand, Settings>(
            services,
            "log",
            "Show the Home Assistant error log",
            result => new Settings
            {
                Limit = result.GetValue(LimitOption),
                Level = result.GetValue(LevelOption),
                WithTrace = result.GetValue(WithTraceOption),
            },
            LimitOption,
            LevelOption,
            WithTraceOption
        );

    public sealed record Settings : HausSettings
    {
        public int? Limit { get; init; }

        public string? Level { get; init; }

        public bool WithTrace { get; init; }

        public override string? Validate()
        {
            if (Level is not null && !Levels.Contains(Level, StringComparer.OrdinalIgnoreCase))
                return $"--level must be one of: {string.Join(", ", Levels)}.";
            if (Limit is <= 0)
                return "--limit must be positive.";
            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var entries = (await client.SystemLog.ListAsync(cancellationToken)).ToList();
        entries.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));

        if (settings.Level is { } level)
            entries = entries
                .Where(e => string.Equals(e.Level, level, StringComparison.OrdinalIgnoreCase))
                .ToList();

        if (settings.Limit is { } n)
            entries = entries.Take(n).ToList();

        OutputHelper.WriteResult(
            settings,
            entries,
            humanOutput: () => WriteHumanOutput(entries, settings.WithTrace),
            porcelainOutput: () => WritePorcelainOutput(entries)
        );

        return 0;
    }

    private static void WriteHumanOutput(List<SystemLogEntry> entries, bool withTrace)
    {
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No log entries.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Time")
            .AddColumn("Level")
            .AddColumn("Logger")
            .AddColumn("Message");

        foreach (var entry in entries)
        {
            var msg = entry.Message.EscapeMarkup();
            if (entry.Count > 1)
                msg = $"{msg} [dim](×{entry.Count})[/]";
            if (withTrace && !string.IsNullOrWhiteSpace(entry.Exception))
                msg += $"\n[dim]{entry.Exception.EscapeMarkup()}[/]";

            table.AddRow(
                FormatTimeLocal(entry.Timestamp).EscapeMarkup(),
                LevelMarkup(entry.Level),
                entry.Name.EscapeMarkup(),
                msg
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{entries.Count} entr{(entries.Count == 1 ? "y" : "ies")}[/]");
    }

    private static void WritePorcelainOutput(List<SystemLogEntry> entries)
    {
        OutputHelper.WriteColumns(
            ["WHEN", "LEVEL", "LOGGER", "COUNT", "MESSAGE"],
            entries.Select(e =>
                new[]
                {
                    FormatTimeIso(e.Timestamp),
                    e.Level,
                    e.Name,
                    e.Count.ToString(CultureInfo.InvariantCulture),
                    e.Message.ReplaceLineEndings(" "),
                }
            )
        );
    }

    private static string LevelMarkup(string level) =>
        level.ToUpperInvariant() switch
        {
            "ERROR" or "CRITICAL" or "FATAL" => $"[red]{level.EscapeMarkup()}[/]",
            "WARNING" or "WARN" => $"[yellow]{level.EscapeMarkup()}[/]",
            "INFO" => $"[cyan]{level.EscapeMarkup()}[/]",
            _ => level.EscapeMarkup(),
        };

    private static string FormatTimeLocal(double unix) =>
        DateTimeOffset
            .FromUnixTimeMilliseconds((long)(unix * 1000))
            .ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static string FormatTimeIso(double unix) =>
        DateTimeOffset
            .FromUnixTimeMilliseconds((long)(unix * 1000))
            .ToString("o", CultureInfo.InvariantCulture);
}
