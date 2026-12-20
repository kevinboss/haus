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

    private static readonly Option<bool?> ShowInSidebarOption = new("--show-in-sidebar");

    private static readonly Option<bool> HideFromSidebarOption = new("--hide-from-sidebar");

    private static readonly Option<bool?> RequireAdminOption = new("--require-admin");

    private static readonly Option<bool> AllowNonAdminOption = new("--allow-non-admin");

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardUpdateCommand, Settings>(
            services,
            "update",
            "Update a dashboard's registry props (title, icon, sidebar, admin)",
            result => new Settings
            {
                UrlPath = result.GetRequiredValue(UrlPathArgument),
                Title = result.GetValue(TitleOption),
                Icon = result.GetValue(IconOption),
                ShowInSidebar = result.GetValue(ShowInSidebarOption),
                HideFromSidebar = result.GetValue(HideFromSidebarOption),
                RequireAdmin = result.GetValue(RequireAdminOption),
                AllowNonAdmin = result.GetValue(AllowNonAdminOption),
            },
            UrlPathArgument,
            TitleOption,
            IconOption,
            ShowInSidebarOption,
            HideFromSidebarOption,
            RequireAdminOption,
            AllowNonAdminOption
        );

    public sealed record Settings : HausSettings
    {
        public required string UrlPath { get; init; }

        public string? Title { get; init; }

        public string? Icon { get; init; }

        public bool? ShowInSidebar { get; init; }

        public bool HideFromSidebar { get; init; }

        public bool? RequireAdmin { get; init; }

        public bool AllowNonAdmin { get; init; }

        public override string? Validate()
        {
            if (ShowInSidebar is true && HideFromSidebar)
                return "--show-in-sidebar and --hide-from-sidebar are mutually exclusive.";
            if (RequireAdmin is true && AllowNonAdmin)
                return "--require-admin and --allow-non-admin are mutually exclusive.";

            var anySet =
                Title is not null
                || Icon is not null
                || ShowInSidebar is not null
                || HideFromSidebar
                || RequireAdmin is not null
                || AllowNonAdmin;
            return anySet
                ? null
                : "At least one field is required (--title, --icon, --show-in-sidebar/--hide-from-sidebar, --require-admin/--allow-non-admin).";
        }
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

        bool? showInSidebar = settings.HideFromSidebar ? false : settings.ShowInSidebar;
        bool? requireAdmin = settings.AllowNonAdmin ? false : settings.RequireAdmin;

        await client.Lovelace.UpdateDashboardAsync(
            entry.Id,
            new DashboardUpdate(
                Title: settings.Title,
                Icon: settings.Icon,
                ShowInSidebar: showInSidebar,
                RequireAdmin: requireAdmin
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
