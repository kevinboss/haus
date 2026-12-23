using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceCustomAddCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceCustomAddCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlArgument = new("url")
    {
        Description = "GitHub URL of the repository, e.g. https://github.com/owner/name",
    };

    private static readonly Option<string> CategoryOption = Cli.OneOf(
        new Option<string>("--category", "-c")
        {
            Description = "Category of the repository (plugin holds dashboard cards)",
            Required = true,
        },
        MarketplaceRepositories.Categories
    );

    public static Command Define(IServiceProvider services) =>
        Cli.Define<MarketplaceCustomAddCommand, Settings>(
            services,
            "add",
            "Add a GitHub repository to the Marketplace",
            result => new Settings
            {
                Url = result.GetRequiredValue(UrlArgument),
                Category = result.GetRequiredValue(CategoryOption),
            },
            UrlArgument,
            CategoryOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Url { get; init; }

        public required string Category { get; init; }

        public override string? Validate() =>
            MarketplaceRepositories.FullNameFromUrl(Url) is null
                ? "<url> must be a GitHub URL like https://github.com/owner/name."
                : null;
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var fullName = MarketplaceRepositories.FullNameFromUrl(settings.Url)!;
        var existing = await MarketplaceRepositories.FindAsync(client, fullName, cancellationToken);
        if (existing is not null)
        {
            OutputHelper.WriteError(
                settings,
                existing.Custom
                    ? $"{existing.FullName} is already a custom repository."
                    : $"{existing.FullName} is already in the Marketplace catalog, so it needs no custom entry."
            );
            return 1;
        }

        await client.Marketplace.AddCustomAsync(settings.Url, settings.Category, cancellationToken);
        var added = await MarketplaceRepositories.FindAsync(client, fullName, cancellationToken);
        if (added is null)
        {
            OutputHelper.WriteError(
                settings,
                $"The Marketplace did not add {fullName}. Check the URL and the category. "
                    + "`haus log get` shows the reason."
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            added,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Added[/] [bold]{added.FullName.EscapeMarkup()}[/] "
                        + $"({added.Category.EscapeMarkup()}, ID {added.Id.EscapeMarkup()}). "
                        + "Install it with: haus marketplace install "
                        + added.FullName.EscapeMarkup()
                ),
            () => Console.WriteLine(added.Id)
        );
        return 0;
    }
}
