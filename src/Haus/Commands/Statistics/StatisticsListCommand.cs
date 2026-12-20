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

    private static readonly Option<string?> TypeOption = new("--type", "-t")
    {
        Description = "Only statistics that keep a mean (measurements) or a sum (meters)",
        HelpName = "TYPE",
    };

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

        public override string? Validate() =>
            Type is null || StatisticTypes.Contains(Type) ? null : "--type must be mean or sum.";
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
        AnsiConsole.MarkupLine($"[dim]{statistics.Count} statistics[/]");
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
