using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlPathArgument = new("url_path")
    {
        Description = "Dashboard URL path to update",
    };

    private static readonly Option<string?> TitleOption = new("--title")
    {
        Description = "New display title",
        HelpName = "TITLE",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "New MDI icon (pass empty string to clear)",
        HelpName = "ICON",
    };

    private static readonly Option<string?> SidebarOption = DashboardAccess.SidebarOption();

    private static readonly Option<string?> AccessOption = DashboardAccess.AccessOption();

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardUpdateCommand, Settings>(
            services,
            "update",
            "Update a dashboard's registry props (title, icon, sidebar, access)",
            result => new Settings
            {
                UrlPath = result.GetRequiredValue(UrlPathArgument),
                Title = result.GetValue(TitleOption),
                Icon = result.GetValue(IconOption),
                Sidebar = result.GetValue(SidebarOption),
                Access = result.GetValue(AccessOption),
            },
            UrlPathArgument,
            TitleOption,
            IconOption,
            SidebarOption,
            AccessOption
        );

    public sealed record Settings : HausSettings
    {
        public required string UrlPath { get; init; }

        public string? Title { get; init; }

        public string? Icon { get; init; }

        public string? Sidebar { get; init; }

        public string? Access { get; init; }

        public override string? Validate() =>
            Title is not null || Icon is not null || Sidebar is not null || Access is not null
                ? null
                : "No fields to update. Pass at least one option (--title, --icon, --sidebar, --access).";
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
        if (!DashboardLookup.IsRegistered(entry))
        {
            OutputHelper.WriteError(settings, DashboardLookup.NotRegistered(settings.UrlPath));
            return 1;
        }
        if (entry.Mode != DashboardLookup.StorageMode)
        {
            OutputHelper.WriteError(
                settings,
                $"Dashboard '{settings.UrlPath}' is in '{entry.Mode}' mode; only storage-mode dashboards are editable."
            );
            return 1;
        }

        await client.Lovelace.UpdateDashboardAsync(
            entry.Id,
            new DashboardUpdate(
                Title: settings.Title,
                Icon: settings.Icon,
                ShowInSidebar: DashboardAccess.ShowsInSidebar(settings.Sidebar),
                RequireAdmin: DashboardAccess.RequiresAdmin(settings.Access)
            ),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", url_path = settings.UrlPath },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.UrlPath.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.UrlPath)
        );

        return 0;
    }
}
