using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceUninstallCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceUninstallCommand.Settings>(auth)
{
    private static readonly Argument<string> RepositoryArgument = new("repository")
    {
        Description =
            "owner/name, or the repository ID (from `haus marketplace list` or a Spook repair)",
    };

    private static readonly Option<bool> RestartOption = new("--restart")
    {
        Description = "Restart Home Assistant afterwards, so a removed integration is unloaded",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<MarketplaceUninstallCommand, Settings>(
            services,
            "uninstall",
            "Uninstall a repository",
            result => new Settings
            {
                Repository = result.GetRequiredValue(RepositoryArgument),
                Restart = result.GetValue(RestartOption),
            },
            RepositoryArgument,
            RestartOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Repository { get; init; }

        public bool Restart { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var repository = await MarketplaceRepositories.FindAsync(
            client,
            settings.Repository,
            cancellationToken
        );
        if (repository is null)
        {
            OutputHelper.WriteError(
                settings,
                MarketplaceRepositories.NotFound(settings.Repository)
            );
            return 1;
        }
        if (!repository.Installed)
        {
            OutputHelper.WriteError(settings, $"{repository.FullName} is not installed.");
            return 1;
        }

        await client.Marketplace.UninstallAsync(repository.Id, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "uninstalled",
                repository = repository.FullName,
                id = repository.Id,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Uninstalled[/] [bold]{repository.FullName.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(repository.FullName)
        );
        if (MarketplaceRepositories.NeedsRestart(repository))
        {
            if (settings.Restart)
                await MarketplaceRepositories.RestartAsync(client, settings, cancellationToken);
            else
                MarketplaceRepositories.WriteRestartHint(settings);
        }
        return 0;
    }
}
