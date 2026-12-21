using System.CommandLine;

namespace Haus.Commands.Dashboard;

internal static class DashboardAccess
{
    private const string Show = "show";
    private const string Hide = "hide";
    private const string Admin = "admin";
    private const string Everyone = "everyone";

    public static Option<string?> SidebarOption() =>
        Cli.OneOf(
            new Option<string?>("--sidebar")
            {
                Description = "Show or hide the dashboard in the sidebar",
            },
            Show,
            Hide
        );

    public static Option<string?> AccessOption() =>
        Cli.OneOf(
            new Option<string?>("--access")
            {
                Description = "Open the dashboard to admin users only, or to everyone",
            },
            Admin,
            Everyone
        );

    public static bool? ShowsInSidebar(string? sidebar) =>
        sidebar switch
        {
            Show => true,
            Hide => false,
            _ => null,
        };

    public static bool? RequiresAdmin(string? access) =>
        access switch
        {
            Admin => true,
            Everyone => false,
            _ => null,
        };
}
