using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlPathArgument = new("url_path")
    {
        Description = "Dashboard URL path to delete",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a dashboard",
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
        if (!DashboardLookup.IsRegistered(entry))
        {
            OutputHelper.WriteError(settings, DashboardLookup.NotRegistered(settings.UrlPath));
            return 1;
        }

        await client.Lovelace.DeleteDashboardAsync(entry.Id, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", url_path = settings.UrlPath },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.UrlPath.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.UrlPath)
        );

        return 0;
    }
}
