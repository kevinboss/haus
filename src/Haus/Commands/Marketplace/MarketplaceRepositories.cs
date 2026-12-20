using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Marketplace;

internal static class MarketplaceRepositories
{
    public const string IntegrationCategory = "integration";
    private const string GitHubHost = "github.com";

    public static readonly string[] Categories =
    [
        "appdaemon",
        "integration",
        "plugin",
        "python_script",
        "template",
        "theme",
    ];

    public static string CategoryList => string.Join(", ", Categories);

    /// <summary>Finds a repository by <c>owner/name</c> or by the numeric ID Spook's repairs use.</summary>
    public static async Task<MarketplaceRepository?> FindAsync(
        IHassClient client,
        string repository,
        CancellationToken cancellationToken
    )
    {
        var all = await client.Marketplace.ListAsync(cancellationToken: cancellationToken);
        return Find(all, repository);
    }

    internal static MarketplaceRepository? Find(
        IEnumerable<MarketplaceRepository> all,
        string repository
    ) =>
        all.FirstOrDefault(r =>
            r.Id == repository
            || string.Equals(r.FullName, repository, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>The <c>owner/name</c> of a GitHub URL, or null when it is not one.</summary>
    public static string? FullNameFromUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host != GitHubHost)
            return null;
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        return segments.Length == 2 && segments.All(s => s.Length > 0)
            ? $"{segments[0]}/{segments[1].TrimEnd(".git")}"
            : null;
    }

    public static string NotFound(string repository) =>
        $"No repository '{repository}' in the Marketplace. "
        + "Pass owner/name or the repository ID, as `haus marketplace list --all` shows them.";

    /// <summary>
    /// Restarts Home Assistant when asked to, or says that an installed or uninstalled integration
    /// only takes effect after a restart.
    /// </summary>
    public static async Task FinishAsync(
        IHassClient client,
        IOutputSettings settings,
        MarketplaceRepository repository,
        bool restart,
        CancellationToken cancellationToken
    )
    {
        if (repository.Category != IntegrationCategory)
            return;

        if (restart)
        {
            await client.Core.RestartAsync(cancellationToken);
            if (!settings.Json && !settings.Porcelain)
                AnsiConsole.MarkupLine("[green]Restart requested.[/]");
            return;
        }

        if (!settings.Json && !settings.Porcelain)
            AnsiConsole.MarkupLine(
                "[dim]Home Assistant picks up the change after a restart: haus hass restart[/]"
            );
    }
}
