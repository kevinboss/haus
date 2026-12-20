using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Marketplace;

public sealed class MarketplaceGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<MarketplaceGetCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<repository>")]
        [Description(
            "owner/name, or the repository ID (from `haus marketplace list` or a Spook repair)"
        )]
        public required string Repository { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var found = await MarketplaceRepositories.FindAsync(
            client,
            settings.Repository,
            cancellationToken
        );
        if (found is null)
        {
            OutputHelper.WriteError(
                settings,
                MarketplaceRepositories.NotFound(settings.Repository)
            );
            return 1;
        }

        var repository = await client.Marketplace.GetAsync(found.Id, cancellationToken);
        var rows = Rows(repository);

        OutputHelper.WriteResult(
            settings,
            repository,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Property")
                    .AddColumn("Value");
                foreach (var (key, value) in rows)
                    table.AddRow($"[bold]{key}[/]", value.EscapeMarkup());
                AnsiConsole.Write(table);
            },
            () =>
            {
                foreach (var (key, value) in rows)
                    OutputHelper.WriteKeyValue(key.ToLowerInvariant().Replace(' ', '_'), value);
            }
        );

        return 0;
    }

    private static List<(string Key, string Value)> Rows(MarketplaceRepository r) =>
        [
            ("Repository", r.FullName),
            ("Name", r.Name ?? ""),
            ("ID", r.Id),
            ("Category", r.Category),
            ("Domain", r.Domain ?? ""),
            ("Installed", r.Installed ? r.InstalledVersion ?? "yes" : "no"),
            ("Available", r.AvailableVersion ?? ""),
            ("Pre-releases", r.Beta == true ? "shown" : "hidden"),
            ("Custom", r.Custom ? "yes" : "no"),
            ("Stars", r.Stars.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Update entity", r.UpdateEntityId ?? ""),
            ("Local path", r.LocalPath ?? ""),
            ("Description", r.Description ?? ""),
        ];
}
