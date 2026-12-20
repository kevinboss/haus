using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceInstallCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceInstallCommand.Settings>(auth)
{
    private static readonly Argument<string> RepositoryArgument = new("repository")
    {
        Description = "owner/name, or the repository ID (from `haus marketplace list`)",
    };

    private static readonly Option<string?> VersionOption = new("--version")
    {
        Description = "Release tag or branch to install. Default: the latest release",
        HelpName = "TAG",
    };

    private static readonly Option<bool> RestartOption = new("--restart")
    {
        Description = "Restart Home Assistant afterwards, so an integration takes effect",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<MarketplaceInstallCommand, Settings>(
            services,
            "install",
            "Install a repository, or update it to the latest release",
            result => new Settings
            {
                Repository = result.GetRequiredValue(RepositoryArgument),
                Version = result.GetValue(VersionOption),
                Restart = result.GetValue(RestartOption),
            },
            RepositoryArgument,
            VersionOption,
            RestartOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Repository { get; init; }

        public string? Version { get; init; }

        public bool Restart { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var before = await MarketplaceRepositories.FindAsync(
            client,
            settings.Repository,
            cancellationToken
        );
        if (before is null)
        {
            OutputHelper.WriteError(
                settings,
                MarketplaceRepositories.NotFound(settings.Repository)
            );
            return 1;
        }

        await client.Marketplace.InstallAsync(before.Id, settings.Version, cancellationToken);
        var after = await client.Marketplace.GetAsync(before.Id, cancellationToken);

        WriteInstalled(settings, before, after);
        if (MarketplaceRepositories.NeedsRestart(after))
        {
            if (settings.Restart)
                await MarketplaceRepositories.RestartAsync(client, settings, cancellationToken);
            else
                MarketplaceRepositories.WriteRestartHint(settings);
        }
        return 0;
    }

    private static void WriteInstalled(
        Settings settings,
        MarketplaceRepository before,
        MarketplaceRepository after
    )
    {
        var from = before.Installed ? before.InstalledVersion : null;
        var to = after.InstalledVersion ?? "";
        OutputHelper.WriteResult(
            settings,
            new
            {
                action = from is null ? "installed" : "updated",
                repository = after.FullName,
                id = after.Id,
                from,
                to,
            },
            () =>
                AnsiConsole.MarkupLine(
                    from is null
                        ? $"[green]Installed[/] [bold]{after.FullName.EscapeMarkup()}[/] {to.EscapeMarkup()}"
                        : $"[green]Updated[/] [bold]{after.FullName.EscapeMarkup()}[/] from {from.EscapeMarkup()} to {to.EscapeMarkup()}"
                ),
            () => Console.WriteLine(after.FullName)
        );
    }
}
