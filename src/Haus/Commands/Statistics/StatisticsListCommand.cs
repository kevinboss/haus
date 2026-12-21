using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Statistics;

public sealed class StatisticsListCommand(IAuthService auth, IHassClient client)
    : HausCommand<StatisticsListCommand.Settings>(auth)
{
    private static readonly string[] StatisticTypes = ["mean", "sum"];

    private static readonly Option<string?> TypeOption = Cli.OneOf(
        new Option<string?>("--type", "-t")
        {
            Description = "Only statistics that keep a mean (measurements) or a sum (meters)",
        },
        StatisticTypes
    );

    public static Command Define(IServiceProvider services) =>
        Cli.Define<StatisticsListCommand, Settings>(
            services,
            "list",
            "List the statistics the recorder keeps",
            result => new Settings { Type = result.GetValue(TypeOption) },
            TypeOption
        );

    public sealed record Settings : HausSettings
    {
        public string? Type { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var statistics = await client.Statistics.ListAsync(settings.Type, cancellationToken);
        var sorted = statistics.OrderBy(s => s.StatisticId, StringComparer.Ordinal).ToList();

        OutputHelper.WriteResult(
            settings,
            sorted,
            () => WriteTable(sorted),
            () =>
                OutputHelper.WriteColumns(
                    ["STATISTIC ID", "NAME", "SOURCE", "UNIT", "TYPE"],
                    sorted.Select(s =>
                        new[] { s.StatisticId, s.Name ?? "", s.Source ?? "", s.Unit ?? "", Kind(s) }
                    )
                )
        );

        return 0;
    }

    private static void WriteTable(List<StatisticMetadata> statistics)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Statistic ID")
            .AddColumn("Name")
            .AddColumn("Source")
            .AddColumn("Unit")
            .AddColumn("Type");

        foreach (var s in statistics)
            table.AddRow(
                s.StatisticId.EscapeMarkup(),
                (s.Name ?? "").EscapeMarkup(),
                (s.Source ?? "").EscapeMarkup(),
                (s.Unit ?? "").EscapeMarkup(),
                Kind(s)
            );

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(statistics.Count, "statistic")}[/]");
    }

    private static string Kind(StatisticMetadata s) =>
        (s.HasMean, s.HasSum) switch
        {
            (true, true) => "mean, sum",
            (true, false) => "mean",
            (false, true) => "sum",
            _ => "",
        };
}
