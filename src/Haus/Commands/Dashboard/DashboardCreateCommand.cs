using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardCreateCommand.Settings>(auth)
{
    private static readonly Option<string> UrlPathOption = new("--url-path")
    {
        Description = "URL path for the new dashboard (e.g. 'kitchen-tablet'; must be unique)",
        HelpName = "PATH",
        Required = true,
    };

    private static readonly Option<string> TitleOption = new("--title")
    {
        Description = "Display title shown in the sidebar",
        HelpName = "TITLE",
        Required = true,
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "MDI icon (e.g. mdi:tablet)",
        HelpName = "ICON",
    };

    private static readonly Option<bool?> ShowInSidebarOption = new("--show-in-sidebar")
    {
        Description = "Show this dashboard in the sidebar (default: true)",
    };

    private static readonly Option<bool> RequireAdminOption = new("--require-admin")
    {
        Description = "Restrict access to admin users",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardCreateCommand, Settings>(
            services,
            "create",
            "Create a new storage-mode dashboard",
            result => new Settings
            {
                UrlPath = result.GetRequiredValue(UrlPathOption),
                Title = result.GetRequiredValue(TitleOption),
                Icon = result.GetValue(IconOption),
                ShowInSidebar = result.GetValue(ShowInSidebarOption),
                RequireAdmin = result.GetValue(RequireAdminOption),
            },
            UrlPathOption,
            TitleOption,
            IconOption,
            ShowInSidebarOption,
            RequireAdminOption
        );

    public sealed record Settings : HausSettings
    {
        public required string UrlPath { get; init; }

        public required string Title { get; init; }

        public string? Icon { get; init; }

        public bool? ShowInSidebar { get; init; }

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
