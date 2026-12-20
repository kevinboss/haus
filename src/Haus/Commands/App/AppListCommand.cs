using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.App;

public sealed class AppListCommand(IAuthService auth, IHassClient client)
    : HausCommand<AppListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<AppListCommand, Settings>(
            services,
            "list",
            "List installed apps with state and version",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var apps = (await client.Apps.ListAsync(cancellationToken))
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            apps,
            humanOutput: () => WriteHuman(apps),
            porcelainOutput: () => WritePorcelain(apps)
        );

        return 0;
    }

    private static void WriteHuman(List<AppSummary> apps)
    {
        if (apps.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No apps installed.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Slug")
            .AddColumn("Name")
            .AddColumn("State")
            .AddColumn("Version");

        foreach (var a in apps)
        {
            var state = a.State switch
            {
                "started" => "[green]started[/]",
                "error" => "[red]error[/]",
                _ => $"[dim]{(a.State ?? "").EscapeMarkup()}[/]",
            };
            var version = a.UpdateAvailable
                ? $"{a.Version?.EscapeMarkup()} [yellow]→ {a.VersionLatest?.EscapeMarkup()}[/]"
                : a.Version?.EscapeMarkup() ?? "";
            table.AddRow(a.Slug.EscapeMarkup(), a.Name.EscapeMarkup(), state, version);
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{apps.Count} app{(apps.Count == 1 ? "" : "s")}[/]");
    }

    private static void WritePorcelain(List<AppSummary> apps) =>
        OutputHelper.WriteColumns(
            ["SLUG", "NAME", "STATE", "VERSION", "LATEST"],
            apps.Select(a =>
                new[] { a.Slug, a.Name, a.State ?? "", a.Version ?? "", a.VersionLatest ?? "" }
            )
        );
}
