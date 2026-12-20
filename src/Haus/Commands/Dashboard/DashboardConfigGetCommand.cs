using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardConfigGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardConfigGetCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlPathArgument = new("url_path")
    {
        Description = "Dashboard URL path (e.g. 'lovelace' for the default, or your custom path)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardConfigGetCommand, Settings>(
            services,
            "get",
            "Get dashboard config (views/cards)",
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
        if (await DashboardLookup.FindAsync(client, settings.UrlPath, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, DashboardLookup.NotFound(settings.UrlPath));
            return 1;
        }

        if (
            await DashboardLookup.GetConfigAsync(client, settings.UrlPath, cancellationToken)
            is not { } config
        )
        {
            OutputHelper.WriteError(settings, DashboardLookup.NoSavedConfig(settings.UrlPath));
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            config,
            () => WriteHumanOutput(config, settings.UrlPath),
            () => WritePorcelainOutput(config)
        );

        return 0;
    }

    private static void WriteHumanOutput(JsonElement config, string urlPath)
    {
        var views =
            config.TryGetProperty("views", out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().ToList()
                : [];

        AnsiConsole.MarkupLine($"[bold]{urlPath.EscapeMarkup()}[/]");
        if (config.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
            AnsiConsole.MarkupLine($"[dim]Title:[/]  {(t.GetString() ?? "").EscapeMarkup()}");
        AnsiConsole.MarkupLine($"[dim]Views:[/]  {views.Count}");
        AnsiConsole.WriteLine();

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
            .AddColumn("Icon")
            .AddColumn(new TableColumn("Cards").RightAligned());

        var i = 0;
        foreach (var view in views)
        {
            var title = view.TryGetProperty("title", out var vt) ? vt.GetString() ?? "" : "";
            var path = view.TryGetProperty("path", out var vp) ? vp.GetString() ?? "" : "";
            var icon = view.TryGetProperty("icon", out var vi) ? vi.GetString() ?? "" : "";
            var cards =
                view.TryGetProperty("cards", out var vc) && vc.ValueKind == JsonValueKind.Array
                    ? vc.GetArrayLength()
                    : 0;

            table.AddRow(
                (i++).ToString(CultureInfo.CurrentCulture),
                title.EscapeMarkup(),
                path.EscapeMarkup(),
                icon.EscapeMarkup(),
                cards.ToString(CultureInfo.CurrentCulture)
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[dim]Use --json to view the full config.[/]");
    }

    private static void WritePorcelainOutput(JsonElement config)
    {
        var views =
            config.TryGetProperty("views", out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().ToList()
                : [];

        var i = 0;
        OutputHelper.WriteColumns(
            ["INDEX", "TITLE", "PATH", "ICON", "CARDS"],
            views.Select(view =>
                new[]
                {
                    (i++).ToString(CultureInfo.InvariantCulture),
                    view.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                    view.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "",
                    view.TryGetProperty("icon", out var ic) ? ic.GetString() ?? "" : "",
                    (
                        view.TryGetProperty("cards", out var c)
                        && c.ValueKind == JsonValueKind.Array
                            ? c.GetArrayLength()
                            : 0
                    ).ToString(CultureInfo.InvariantCulture),
                }
            )
        );
    }
}
