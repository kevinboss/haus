using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Dashboard;

public sealed class DashboardCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardCreateCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandOption("--url-path <PATH>", isRequired: true)]
        [Description("URL path for the new dashboard (e.g. 'kitchen-tablet'; must be unique)")]
        public required string UrlPath { get; init; }

        [CommandOption("--title <TITLE>", isRequired: true)]
        [Description("Display title shown in the sidebar")]
        public required string Title { get; init; }

        [CommandOption("--icon <ICON>")]
        [Description("MDI icon (e.g. mdi:tablet)")]
        public string? Icon { get; init; }

        [CommandOption("--show-in-sidebar")]
        [Description("Show this dashboard in the sidebar (default: true)")]
        public bool? ShowInSidebar { get; init; }

        [CommandOption("--require-admin")]
        [Description("Restrict access to admin users")]
        public bool RequireAdmin { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var created = await client.Lovelace.CreateDashboardAsync(
            new NewDashboard(
                UrlPath: settings.UrlPath,
                Title: settings.Title,
                Icon: settings.Icon,
                ShowInSidebar: settings.ShowInSidebar ?? true,
                RequireAdmin: settings.RequireAdmin
            ),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            created,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] [bold]{settings.UrlPath.EscapeMarkup()}[/] — \"{settings.Title.EscapeMarkup()}\""
                ),
            () => Console.WriteLine(settings.UrlPath)
        );

        return 0;
    }
}
