using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceCustomRemoveCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceCustomRemoveCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<repository>")]
        [Description("owner/name, or the repository ID (from `haus marketplace custom list`)")]
        public required string Repository { get; init; }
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
        var problem = repository switch
        {
            null => MarketplaceRepositories.NotFound(settings.Repository),
            { Custom: false } => $"{repository.FullName} is not a custom repository.",
            { Installed: true } => $"{repository.FullName} is installed. Uninstall it first: "
                + $"haus marketplace uninstall {repository.FullName}",
            _ => null,
        };
        if (problem is not null)
        {
            OutputHelper.WriteError(settings, problem);
            return 1;
        }

        await client.Marketplace.RemoveCustomAsync(repository!.Id, cancellationToken);
        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "removed",
                repository = repository.FullName,
                id = repository.Id,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Removed[/] custom repository [bold]{repository.FullName.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(repository.FullName)
        );
        return 0;
    }
}
