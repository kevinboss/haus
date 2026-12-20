using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardListCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardListCommand, Settings>(
            services,
            "list",
            "List dashboards",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var entries = await DashboardLookup.ListAsync(client, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            entries,
            () => WriteHumanOutput(entries),
            () => WritePorcelainOutput(entries)
        );

        return 0;
    }

    private static void WriteHumanOutput(IReadOnlyList<DashboardRegistryEntry> entries)
    {
        if (entries.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No dashboards.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("URL path")
            .AddColumn("Title")
            .AddColumn("Icon")
            .AddColumn("Mode")
            .AddColumn("Sidebar")
            .AddColumn("Admin only");

        foreach (var e in entries)
        {
            table.AddRow(
                e.UrlPath.EscapeMarkup(),
                e.Title.EscapeMarkup(),
                (e.Icon ?? "").EscapeMarkup(),
                e.Mode.EscapeMarkup(),
                e.ShowInSidebar ? "[green]yes[/]" : "[dim]no[/]",
                e.RequireAdmin ? "[yellow]yes[/]" : "[dim]no[/]"
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            $"[dim]{entries.Count} dashboard{(entries.Count == 1 ? "" : "s")}[/]"
        );
    }

    private static void WritePorcelainOutput(IReadOnlyList<DashboardRegistryEntry> entries)
    {
        OutputHelper.WriteColumns(
            ["URL_PATH", "TITLE", "ICON", "MODE", "SIDEBAR", "ADMIN_ONLY"],
            entries.Select(e =>
                new[]
                {
                    e.UrlPath,
                    e.Title,
                    e.Icon ?? "",
                    e.Mode,
                    e.ShowInSidebar ? "yes" : "no",
                    e.RequireAdmin ? "yes" : "no",
                }
            )
        );
    }
}
