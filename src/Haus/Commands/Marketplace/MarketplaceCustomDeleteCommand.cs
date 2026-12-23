using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceCustomDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceCustomDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> RepositoryArgument = new("repository")
    {
        Description = "owner/name, or the repository ID (from `haus marketplace custom list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<MarketplaceCustomDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a custom repository",
            result => new Settings { Repository = result.GetRequiredValue(RepositoryArgument) },
            RepositoryArgument
        );

    public sealed record Settings : HausSettings
    {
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
                action = "deleted",
                repository = repository.FullName,
                id = repository.Id,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] custom repository [bold]{repository.FullName.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(repository.FullName)
        );
        return 0;
    }
}
