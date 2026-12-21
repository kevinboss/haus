using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceCustomListCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceCustomListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<MarketplaceCustomListCommand, Settings>(
            services,
            "list",
            "List the custom repositories",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var custom = (await client.Marketplace.ListAsync(cancellationToken: cancellationToken))
            .Where(r => r.Custom)
            .OrderBy(r => r.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            custom,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Repository")
                    .AddColumn("Category")
                    .AddColumn("Installed")
                    .AddColumn("ID");
                foreach (var r in custom)
                    table.AddRow(
                        r.FullName.EscapeMarkup(),
                        r.Category.EscapeMarkup(),
                        r.Installed ? (r.InstalledVersion ?? "").EscapeMarkup() : "[dim]-[/]",
                        r.Id.EscapeMarkup()
                    );
                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine(
                    $"[dim]{OutputHelper.Count(custom.Count, "custom repository", "custom repositories")}[/]"
                );
            },
            () =>
                OutputHelper.WriteColumns(
                    ["REPOSITORY", "CATEGORY", "INSTALLED", "ID"],
                    custom.Select(r =>
                        new[]
                        {
                            r.FullName,
                            r.Category,
                            r.Installed ? r.InstalledVersion ?? "" : "",
                            r.Id,
                        }
                    )
                )
        );

        return 0;
    }
}
