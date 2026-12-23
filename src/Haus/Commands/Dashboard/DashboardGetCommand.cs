using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardGetCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlPathArgument = new("url_path")
    {
        Description = "Dashboard URL path ('lovelace' for the default)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardGetCommand, Settings>(
            services,
            "get",
            "Get dashboard registry props and view summary",
            result => new Settings { UrlPath = result.GetRequiredValue(UrlPathArgument) },
            UrlPathArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string UrlPath { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var entry = await DashboardLookup.FindAsync(client, settings.UrlPath, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, DashboardLookup.NotFound(settings.UrlPath));
            return 1;
        }

        var config = await DashboardLookup.GetConfigAsync(
            client,
            settings.UrlPath,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { registry = entry, config },
            () => WriteHumanOutput(entry, config),
            () => WritePorcelainOutput(entry, config ?? default)
        );

        return 0;
    }

    private static void WriteHumanOutput(DashboardRegistryEntry entry, JsonElement? saved)
    {
        var registryId = DashboardLookup.IsRegistered(entry) ? entry.Id : "—";
        var summary = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Property")
            .AddColumn("Value");
        summary.AddRow("[dim]URL Path[/]", entry.UrlPath.EscapeMarkup());
        summary.AddRow("[dim]Title[/]", entry.Title.EscapeMarkup());
        summary.AddRow("[dim]Icon[/]", (entry.Icon ?? "—").EscapeMarkup());
        summary.AddRow("[dim]Mode[/]", entry.Mode.EscapeMarkup());
        summary.AddRow("[dim]Sidebar[/]", entry.ShowInSidebar ? "[green]yes[/]" : "[dim]no[/]");
        summary.AddRow("[dim]Admin only[/]", entry.RequireAdmin ? "[yellow]yes[/]" : "[dim]no[/]");
        summary.AddRow("[dim]Registry ID[/]", registryId.EscapeMarkup());
        AnsiConsole.Write(summary);
        AnsiConsole.WriteLine();

        if (saved is not { ValueKind: JsonValueKind.Object } config)
        {
            AnsiConsole.MarkupLine(
                $"[dim]{DashboardLookup.NoSavedConfig(entry.UrlPath).EscapeMarkup()}[/]"
            );
            return;
        }

        var views =
            config.TryGetProperty("views", out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().ToList()
                : [];

        AnsiConsole.MarkupLine($"[bold]Views ({views.Count})[/]");
        if (views.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No views.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("#")
            .AddColumn("Title")
            .AddColumn("Path")
            .AddColumn(new TableColumn("Cards").RightAligned());

        var i = 0;
        foreach (var view in views)
        {
            var title = view.TryGetProperty("title", out var vt) ? vt.GetString() ?? "" : "";
            var path = view.TryGetProperty("path", out var vp) ? vp.GetString() ?? "" : "";
            var cards =
                view.TryGetProperty("cards", out var vc) && vc.ValueKind == JsonValueKind.Array
                    ? vc.GetArrayLength()
                    : 0;

            table.AddRow(
                (i++).ToString(CultureInfo.CurrentCulture),
                title.EscapeMarkup(),
                path.EscapeMarkup(),
                cards.ToString(CultureInfo.CurrentCulture)
            );
        }
        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[dim]Use `dashboard config get` for the full view config.[/]");
    }

    private static void WritePorcelainOutput(DashboardRegistryEntry entry, JsonElement config)
    {
        OutputHelper.WriteKeyValue("url_path", entry.UrlPath);
        OutputHelper.WriteKeyValue("title", entry.Title);
        OutputHelper.WriteKeyValue("icon", entry.Icon ?? "");
        OutputHelper.WriteKeyValue("mode", entry.Mode);
        OutputHelper.WriteKeyValue("sidebar", entry.ShowInSidebar ? "yes" : "no");
        OutputHelper.WriteKeyValue("admin_only", entry.RequireAdmin ? "yes" : "no");
        OutputHelper.WriteKeyValue("registry_id", entry.Id);

        var views =
            config.ValueKind == JsonValueKind.Object
            && config.TryGetProperty("views", out var v)
            && v.ValueKind == JsonValueKind.Array
                ? v.GetArrayLength()
                : 0;
        OutputHelper.WriteKeyValue("views", views.ToString(CultureInfo.InvariantCulture));
    }
}
