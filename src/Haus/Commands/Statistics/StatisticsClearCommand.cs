using System.ComponentModel;
using System.Text.RegularExpressions;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Statistics;

public sealed class StatisticsClearCommand(IAuthService auth, IHassClient client)
    : HausCommand<StatisticsClearCommand.Settings>(auth)
{
    private const string OrphanedIssue = "no_state";

    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "[statistic_ids]")]
        [Description(
            "Statistic IDs to clear. * matches any characters and ? matches one (e.g. 'sensor.a1_mini_*')"
        )]
        public string[] StatisticIds { get; init; } = [];

        [CommandOption("--orphaned")]
        [Description("Also clear every statistic whose entity no longer exists")]
        public bool Orphaned { get; init; }

        [CommandOption("-y|--yes")]
        [Description("Clear without asking first")]
        public bool Yes { get; init; }

        public override ValidationResult Validate() =>
            StatisticIds.Length > 0 || Orphaned
                ? ValidationResult.Success()
                : ValidationResult.Error("Name the statistics to clear, or pass --orphaned.");
    }

    internal sealed record Selection(
        IReadOnlyList<string> StatisticIds,
        IReadOnlyList<string> Unmatched
    );

    protected override bool ShowsSpinner(Settings settings) => settings.Yes;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var known = await client.Statistics.ListAsync(cancellationToken: cancellationToken);
        var orphaned = settings.Orphaned ? await OrphanedAsync(cancellationToken) : [];
        var selection = Select(settings.StatisticIds, known.Select(s => s.StatisticId), orphaned);

        if (selection.Unmatched.Count > 0)
            return WriteUnmatched(settings, selection.Unmatched);

        if (selection.StatisticIds.Count == 0)
        {
            WriteCleared(settings, selection.StatisticIds);
            return 0;
        }

        if (!settings.Yes && !Confirm(settings, selection.StatisticIds))
            return 1;

        if (await ClearAsync(selection.StatisticIds, cancellationToken))
            WriteCleared(settings, selection.StatisticIds);
        else
            WriteQueued(settings, selection.StatisticIds);
        return 0;
    }

    // The recorder deletes in its own queue, and Home Assistant stops waiting for it after a
    // while. The deletion usually still lands, so a timeout counts as done once the statistics
    // are gone from the list.
    private async Task<bool> ClearAsync(
        IReadOnlyList<string> statisticIds,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await client.Statistics.ClearAsync(statisticIds, cancellationToken);
            return true;
        }
        catch (HassWebSocketException ex) when (ex.Code == HassWebSocketException.TimeoutCode)
        {
            var listed = await client.Statistics.ListAsync(cancellationToken: cancellationToken);
            return !listed.Any(s => statisticIds.Contains(s.StatisticId));
        }
    }

    private static int WriteUnmatched(Settings settings, IReadOnlyList<string> unmatched)
    {
        OutputHelper.WriteError(
            settings,
            $"No statistic matches {string.Join(", ", unmatched.Select(p => $"'{p}'"))}. "
                + "Run `haus statistics list` to see the statistic IDs."
        );
        return 1;
    }

    internal static Selection Select(
        IEnumerable<string> patterns,
        IEnumerable<string> known,
        IEnumerable<string> orphaned
    )
    {
        var knownIds = known.ToList();
        var selected = new SortedSet<string>(orphaned, StringComparer.Ordinal);
        var unmatched = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = knownIds.Where(id => Matches(pattern, id)).ToList();
            if (matches.Count == 0)
                unmatched.Add(pattern);
            selected.UnionWith(matches);
        }
        return new Selection(selected.ToList(), unmatched);
    }

    private static bool Matches(string pattern, string id) =>
        pattern.Contains('*') || pattern.Contains('?')
            ? Regex.IsMatch(
                id,
                "^" + Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".") + "$"
            )
            : string.Equals(pattern, id, StringComparison.Ordinal);

    private async Task<string[]> OrphanedAsync(CancellationToken cancellationToken)
    {
        var issues = await client.Statistics.ValidateAsync(cancellationToken);
        return issues
            .Where(kv => kv.Value.Any(i => i.Type == OrphanedIssue))
            .Select(kv => kv.Key)
            .ToArray();
    }

    private static bool Confirm(Settings settings, IReadOnlyList<string> statisticIds)
    {
        var count = Count(statisticIds.Count);
        if (settings.Json || settings.Porcelain || !AnsiConsole.Profile.Capabilities.Interactive)
        {
            OutputHelper.WriteError(
                settings,
                $"This deletes the history of {count} for good. Pass --yes to clear them."
            );
            return false;
        }

        foreach (var id in statisticIds)
            AnsiConsole.WriteLine(id);
        if (AnsiConsole.Confirm($"Delete the history of {count} for good?", false))
            return true;

        AnsiConsole.MarkupLine("[dim]Nothing was cleared.[/]");
        return false;
    }

    private static void WriteCleared(Settings settings, IReadOnlyList<string> statisticIds) =>
        OutputHelper.WriteResult(
            settings,
            new { action = "cleared", statistic_ids = statisticIds },
            () =>
                AnsiConsole.MarkupLine(
                    statisticIds.Count == 0
                        ? "[dim]Nothing to clear.[/]"
                        : $"[green]Cleared[/] {Count(statisticIds.Count)}."
                ),
            () => WriteIds(statisticIds)
        );

    private static void WriteQueued(Settings settings, IReadOnlyList<string> statisticIds)
    {
        OutputHelper.WriteWarning(
            settings,
            "Home Assistant queued the deletion but did not finish it in time. "
                + "Run `haus statistics list` in a while to check that they are gone."
        );
        OutputHelper.WriteResult(
            settings,
            new { action = "queued", statistic_ids = statisticIds },
            () =>
                AnsiConsole.MarkupLine(
                    $"[yellow]Queued[/] the deletion of {Count(statisticIds.Count)}."
                ),
            () => WriteIds(statisticIds)
        );
    }

    private static void WriteIds(IReadOnlyList<string> statisticIds)
    {
        foreach (var id in statisticIds)
            Console.WriteLine(id);
    }

    private static string Count(int count) => count == 1 ? "1 statistic" : $"{count} statistics";
}
