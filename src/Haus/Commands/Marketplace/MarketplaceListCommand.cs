using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceListCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceListCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandOption("-a|--all")]
        [Description("List the whole catalog, not only the installed repositories")]
        public bool All { get; init; }

        [CommandOption("-c|--category <CATEGORY>")]
        [Description(
            "Only this category: appdaemon, integration, plugin (dashboard), python_script, template, theme"
        )]
        public string? Category { get; init; }

        public override ValidationResult Validate() =>
            Category is null || MarketplaceRepositories.Categories.Contains(Category)
                ? ValidationResult.Success()
                : ValidationResult.Error(
                    $"--category must be one of: {MarketplaceRepositories.CategoryList}."
                );
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var repositories = await client.Marketplace.ListAsync(
            settings.Category is null ? null : [settings.Category],
            cancellationToken
        );
        var shown = repositories
            .Where(r => settings.All || r.Installed)
            .OrderBy(r => r.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            shown,
            () => WriteTable(shown, settings.All),
            () =>
                OutputHelper.WriteColumns(
                    ["REPOSITORY", "CATEGORY", "INSTALLED", "AVAILABLE", "ID"],
                    shown.Select(r =>
                        new[]
                        {
                            r.FullName,
                            r.Category,
                            r.Installed ? r.InstalledVersion ?? "" : "",
                            r.AvailableVersion ?? "",
                            r.Id,
                        }
                    )
                )
        );

        return 0;
    }

    private static void WriteTable(List<MarketplaceRepository> repositories, bool all)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Repository")
            .AddColumn("Category")
            .AddColumn("Installed")
            .AddColumn("Available")
            .AddColumn("ID");

        foreach (var r in repositories)
            table.AddRow(
                r.FullName.EscapeMarkup(),
                r.Category.EscapeMarkup(),
                r.Installed ? (r.InstalledVersion ?? "").EscapeMarkup() : "[dim]-[/]",
                r.PendingUpgrade
                    ? $"[yellow]{(r.AvailableVersion ?? "").EscapeMarkup()}[/]"
                    : (r.AvailableVersion ?? "").EscapeMarkup(),
                r.Id.EscapeMarkup()
            );

        AnsiConsole.Write(table);
        var updates = repositories.Count(r => r.PendingUpgrade);
        AnsiConsole.MarkupLine(
            $"[dim]{repositories.Count} {(all ? "repositories" : "installed")}"
                + (updates > 0 ? $", {updates} with an update ([yellow]yellow[/][dim])" : "")
                + "[/]"
        );
    }
}
