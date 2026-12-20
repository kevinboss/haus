using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceCustomAddCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceCustomAddCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<url>")]
        [Description("GitHub URL of the repository, e.g. https://github.com/owner/name")]
        public required string Url { get; init; }

        [CommandOption("-c|--category <CATEGORY>", isRequired: true)]
        [Description(
            "Category: appdaemon, integration, plugin (dashboard), python_script, template, theme"
        )]
        public required string Category { get; init; }

        public override ValidationResult Validate()
        {
            if (!MarketplaceRepositories.Categories.Contains(Category))
                return ValidationResult.Error(
                    $"--category must be one of: {MarketplaceRepositories.CategoryList}."
                );
            return MarketplaceRepositories.FullNameFromUrl(Url) is null
                ? ValidationResult.Error(
                    "<url> must be a GitHub URL like https://github.com/owner/name."
                )
                : ValidationResult.Success();
        }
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
                    + "`haus log` shows the reason."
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
