using System.Text.Json;

namespace Haus.HassClient;

public interface IMarketplaceClient
{
    /// <summary>Lists repositories in the Marketplace, installed or not, optionally filtered by category.</summary>
    Task<IReadOnlyList<MarketplaceRepository>> ListAsync(
        IReadOnlyList<string>? categories = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>The full details of one repository, by its ID.</summary>
    Task<MarketplaceRepository> GetAsync(
        string repositoryId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Installs a repository, or updates it when it is already installed.
    /// Without <paramref name="version"/>, the Marketplace takes the latest release.
    /// </summary>
    Task InstallAsync(
        string repositoryId,
        string? version = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes an installed repository's files.</summary>
    Task UninstallAsync(string repositoryId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a custom repository. The Marketplace reports a failure only as an event, so callers
    /// check the list afterwards.
    /// </summary>
    Task AddCustomAsync(string url, string category, CancellationToken cancellationToken = default);

    /// <summary>Removes a custom repository from the Marketplace's list.</summary>
    Task RemoveCustomAsync(string repositoryId, CancellationToken cancellationToken = default);
}

internal sealed class MarketplaceClient(IHassWebSocketClient ws) : IMarketplaceClient
{
    // The Marketplace is HACS built into Home Assistant since 2026.11. Older instances run
    // standalone HACS, which registers the same commands under its own domain and calls
    // install and uninstall download and remove.
    private static readonly MarketplaceFlavor[] Flavors =
    [
        new("marketplace", "repository/install", "repository/uninstall"),
        new("hacs", "repository/download", "repository/remove"),
    ];

    private MarketplaceFlavor? _flavor;

    public async Task<IReadOnlyList<MarketplaceRepository>> ListAsync(
        IReadOnlyList<string>? categories = null,
        CancellationToken cancellationToken = default
    )
    {
        var fields = categories is { Count: > 0 }
            ? new Dictionary<string, object?> { ["categories"] = categories }
            : null;
        var result = await SendAsync(_ => "repositories/list", fields, cancellationToken);
        return result.Deserialize<List<MarketplaceRepository>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<MarketplaceRepository> GetAsync(
        string repositoryId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            _ => "repository/info",
            new Dictionary<string, object?> { ["repository_id"] = repositoryId },
            cancellationToken
        );
        return result.Deserialize<MarketplaceRepository>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException(
                $"The Marketplace returned no repository {repositoryId}."
            );
    }

    public Task InstallAsync(
        string repositoryId,
        string? version = null,
        CancellationToken cancellationToken = default
    )
    {
        var fields = new Dictionary<string, object?> { ["repository"] = repositoryId };
        if (version is not null)
            fields["version"] = version;
        return SendAsync(f => f.InstallCommand, fields, cancellationToken);
    }

    public Task UninstallAsync(
        string repositoryId,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            f => f.UninstallCommand,
            new Dictionary<string, object?> { ["repository"] = repositoryId },
            cancellationToken
        );

    public Task AddCustomAsync(
        string url,
        string category,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            _ => "repositories/add",
            new Dictionary<string, object?> { ["repository"] = url, ["category"] = category },
            cancellationToken
        );

    public Task RemoveCustomAsync(
        string repositoryId,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            _ => "repositories/remove",
            new Dictionary<string, object?> { ["repository"] = repositoryId },
            cancellationToken
        );

    private async Task<JsonElement> SendAsync(
        Func<MarketplaceFlavor, string> command,
        IReadOnlyDictionary<string, object?>? fields,
        CancellationToken cancellationToken
    )
    {
        var flavor = await GetFlavorAsync(cancellationToken);
        return await ws.SendMarketplaceCommandAsync(
            flavor.Domain,
            command(flavor),
            fields,
            cancellationToken
        );
    }

    private async Task<MarketplaceFlavor> GetFlavorAsync(CancellationToken cancellationToken)
    {
        if (_flavor is not null)
            return _flavor;

        var domains = (await ws.ListConfigEntriesAsync(cancellationToken))
            .Select(e => e.Domain)
            .ToHashSet(StringComparer.Ordinal);
        _flavor = Flavors.FirstOrDefault(f => domains.Contains(f.Domain))
            ?? throw new InvalidOperationException(
                "Neither the Marketplace nor HACS is set up in Home Assistant "
                    + $"(no config entry for {string.Join(" or ", Flavors.Select(f => f.Domain))})."
            );
        return _flavor;
    }

    private sealed record MarketplaceFlavor(
        string Domain,
        string InstallCommand,
        string UninstallCommand
    );
}
