using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Statistics;

public sealed class StatisticsValidateCommand(IAuthService auth, IHassClient client)
    : HausCommand<StatisticsValidateCommand.Settings>(auth)
{
    private const string StatisticIdKey = "statistic_id";

    private static readonly Dictionary<string, string> Explanations = new()
    {
        ["no_state"] = "the entity no longer exists",
        ["entity_no_longer_recorded"] = "the entity is no longer recorded",
        ["entity_not_recorded"] = "the recorder excludes the entity",
        ["state_class_removed"] = "the entity no longer has a state class",
        ["units_changed"] = "the unit changed",
        ["mean_type_changed"] = "the kind of mean changed",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<StatisticsValidateCommand, Settings>(
            services,
            "validate",
            "Show the issues Developer tools → Statistics shows",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    internal sealed record Row(string StatisticId, string Issue, string Details);

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var issues = await client.Statistics.ValidateAsync(cancellationToken);
        var rows = issues
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .SelectMany(kv => kv.Value.Select(i => new Row(kv.Key, i.Type, Details(i))))
            .ToList();

        OutputHelper.WriteResult(
            settings,
            issues,
            () => WriteTable(rows),
            () =>
                OutputHelper.WriteColumns(
                    ["STATISTIC ID", "ISSUE", "DETAILS"],
                    rows.Select(r => new[] { r.StatisticId, r.Issue, r.Details })
                )
        );

        return 0;
    }

    internal static string Details(StatisticsIssue issue)
    {
        var data = issue.Data is { ValueKind: JsonValueKind.Object } obj
            ? obj.EnumerateObject()
                .Where(p => p.Name != StatisticIdKey)
                .Select(p => $"{p.Name}: {Value(p.Value)}")
            : [];
        var explanation = Explanations.GetValueOrDefault(issue.Type);
        return string.Join(", ", data.Prepend(explanation).OfType<string>());
    }

    private static string Value(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Null => "none",
            _ => value.GetRawText(),
        };

    private static void WriteTable(List<Row> rows)
    {
        if (rows.Count == 0)
        {
            AnsiConsole.MarkupLine("[green]No statistics issues.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Statistic ID")
            .AddColumn("Issue")
            .AddColumn("Details");
        foreach (var row in rows)
            table.AddRow(
                row.StatisticId.EscapeMarkup(),
                $"[yellow]{row.Issue.EscapeMarkup()}[/]",
                row.Details.EscapeMarkup()
            );

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            $"[dim]{rows.Count} issue{(rows.Count == 1 ? "" : "s")}. "
                + "Statistics whose entity is gone (no_state) can be cleared with "
                + "`haus statistics clear --orphaned`.[/]"
        );
    }
}
