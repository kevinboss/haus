using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.History;

public sealed class HistoryGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<HistoryGetCommand.Settings>(auth)
{
    private static readonly string[] StatisticsPeriods =
    [
        "5minute",
        "hour",
        "day",
        "week",
        "month",
    ];

    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity to fetch state history for",
    };

    private static readonly Option<string> SinceOption = new("--since", "-s")
    {
        Description = "How far back from --until to look (e.g. 30m, 1h, 2d)",
        HelpName = "DURATION",
        DefaultValueFactory = _ => "1h",
    };

    private static readonly Option<string?> UntilOption = new("--until", "-u")
    {
        Description = "End timestamp (ISO 8601). Default: now.",
        HelpName = "ISO_TIMESTAMP",
    };

    private static readonly Option<bool> WithAttributesOption = new("--with-attributes")
    {
        Description = "Include full state attributes (default omits them for compactness)",
    };

    private static readonly Option<string?> StatisticsOption = new("--statistics")
    {
        Description =
            "Use recorder statistics instead of raw state changes. Period: 5minute, hour, day, week, month.",
        HelpName = "PERIOD",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HistoryGetCommand, Settings>(
            services,
            "get",
            "Get state history for an entity",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Since = result.GetRequiredValue(SinceOption),
                Until = result.GetValue(UntilOption),
                WithAttributes = result.GetValue(WithAttributesOption),
                Statistics = result.GetValue(StatisticsOption),
            },
            EntityIdArgument,
            SinceOption,
            UntilOption,
            WithAttributesOption,
            StatisticsOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public string Since { get; init; } = "1h";

        public string? Until { get; init; }

        public bool WithAttributes { get; init; }

        public string? Statistics { get; init; }

        public override string? Validate()
        {
            try
            {
                _ = DurationParser.Parse(Since);
            }
            catch (FormatException ex)
            {
                return ex.Message;
            }

            if (
                Until is not null
                && !DateTimeOffset.TryParse(
                    Until,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out _
                )
            )
                return "--until must be an ISO 8601 timestamp.";

            if (Statistics is not null && !StatisticsPeriods.Contains(Statistics))
                return $"--statistics must be one of: {string.Join(", ", StatisticsPeriods)}.";

            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var endTime = settings.Until is not null
            ? DateTimeOffset.Parse(
                settings.Until,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            )
            : DateTimeOffset.UtcNow;
        var startTime = endTime - DurationParser.Parse(settings.Since);

        return settings.Statistics is not null
            ? await RunStatisticsAsync(settings, startTime, endTime, cancellationToken)
            : await RunStateHistoryAsync(settings, startTime, endTime, cancellationToken);
    }

    private async Task<int> RunStateHistoryAsync(
        Settings settings,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        CancellationToken cancellationToken
    )
    {
        var groups = await client.History.GetAsync(
            startTime,
            [settings.EntityId],
            endTime,
            settings.WithAttributes,
            cancellationToken
        );
        var states = groups.Count > 0 ? groups[0].ToList() : new List<HistoryState>();

        OutputHelper.WriteResult(
            settings,
            states,
            humanOutput: () => WriteHistoryHuman(states, settings.EntityId),
            porcelainOutput: () => WriteHistoryPorcelain(states)
        );

        return 0;
    }

    private async Task<int> RunStatisticsAsync(
        Settings settings,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        CancellationToken cancellationToken
    )
    {
        var byEntity = await client.Statistics.GetDuringPeriodAsync(
            startTime,
            endTime,
            [settings.EntityId],
            settings.Statistics!,
            cancellationToken
        );
        var rows = byEntity.TryGetValue(settings.EntityId, out var r) ? r.ToList() : [];

        OutputHelper.WriteResult(
            settings,
            rows,
            humanOutput: () => WriteStatisticsHuman(rows, settings.EntityId, settings.Statistics!),
            porcelainOutput: () => WriteStatisticsPorcelain(rows)
        );

        return 0;
    }

    private static void WriteHistoryHuman(List<HistoryState> states, string entityId)
    {
        if (states.Count == 0)
        {
            AnsiConsole.MarkupLine($"[dim]No history for {entityId.EscapeMarkup()}.[/]");
            return;
        }

        var table = new Table().Border(TableBorder.Rounded).AddColumn("Time").AddColumn("State");

        foreach (var state in states)
        {
            table.AddRow(
                FormatTimeLocal(state.LastChanged ?? state.LastUpdated).EscapeMarkup(),
                (state.State ?? "").EscapeMarkup()
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            $"[dim]{states.Count} state change{(states.Count == 1 ? "" : "s")} for {entityId.EscapeMarkup()}[/]"
        );
    }

    private static void WriteHistoryPorcelain(List<HistoryState> states)
    {
        OutputHelper.WriteColumns(
            ["WHEN", "STATE"],
            states.Select(s =>
                new[] { FormatTimeIso(s.LastChanged ?? s.LastUpdated), s.State ?? "" }
            )
        );
    }

    private static void WriteStatisticsHuman(
        List<StatisticsRow> rows,
        string entityId,
        string period
    )
    {
        if (rows.Count == 0)
        {
            AnsiConsole.MarkupLine(
                $"[dim]No statistics recorded for {entityId.EscapeMarkup()}. (Sensor needs state_class: measurement to be aggregated.)[/]"
            );
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Start")
            .AddColumn(new TableColumn("Mean").RightAligned())
            .AddColumn(new TableColumn("Min").RightAligned())
            .AddColumn(new TableColumn("Max").RightAligned())
            .AddColumn(new TableColumn("Sum").RightAligned());

        foreach (var row in rows)
        {
            table.AddRow(
                FormatStart(row.Start).EscapeMarkup(),
                FormatNumber(row.Mean),
                FormatNumber(row.Min),
                FormatNumber(row.Max),
                FormatNumber(row.Sum)
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            $"[dim]{rows.Count} {period} period{(rows.Count == 1 ? "" : "s")} for {entityId.EscapeMarkup()}[/]"
        );
    }

    private static void WriteStatisticsPorcelain(List<StatisticsRow> rows)
    {
        OutputHelper.WriteColumns(
            ["START", "MEAN", "MIN", "MAX", "SUM"],
            rows.Select(r =>
                new[]
                {
                    FormatStartIso(r.Start),
                    FormatNumber(r.Mean),
                    FormatNumber(r.Min),
                    FormatNumber(r.Max),
                    FormatNumber(r.Sum),
                }
            )
        );
    }

    private static string FormatNumber(double? value) =>
        value is null ? "" : value.Value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FormatStart(JsonElement start) =>
        start.ValueKind switch
        {
            JsonValueKind.Number => DateTimeOffset
                .FromUnixTimeMilliseconds(start.GetInt64())
                .ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            JsonValueKind.String => FormatTimeLocal(start.GetString()),
            _ => start.ToString(),
        };

    private static string FormatStartIso(JsonElement start) =>
        start.ValueKind switch
        {
            JsonValueKind.Number => DateTimeOffset
                .FromUnixTimeMilliseconds(start.GetInt64())
                .ToString("o", CultureInfo.InvariantCulture),
            JsonValueKind.String => FormatTimeIso(start.GetString()),
            _ => start.ToString(),
        };

    private static string FormatTimeLocal(string? iso) =>
        DateTimeOffset.TryParse(
            iso,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var dt
        )
            ? dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : iso ?? "";

    private static string FormatTimeIso(string? iso) =>
        DateTimeOffset.TryParse(
            iso,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var dt
        )
            ? dt.ToString("o", CultureInfo.InvariantCulture)
            : iso ?? "";
}
