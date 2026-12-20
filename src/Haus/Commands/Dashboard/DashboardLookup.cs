using System.Text.Json;
using Haus.HassClient;

namespace Haus.Commands.Dashboard;

/// <summary>
/// Finds dashboards by URL path, the default dashboard (<c>lovelace</c>) included, and reads
/// their config.
/// </summary>
internal static class DashboardLookup
{
    public const string DefaultUrlPath = "lovelace";
    public const string StorageMode = "storage";

    private const string AutoGenMode = "auto-gen";
    private const string ConfigNotFoundCode = "config_not_found";

    public static async Task<IReadOnlyList<DashboardRegistryEntry>> ListAsync(
        IHassClient client,
        CancellationToken cancellationToken
    )
    {
        var entries = await client.Lovelace.ListDashboardsAsync(cancellationToken);
        return entries.Any(e => e.UrlPath == DefaultUrlPath)
            ? entries
            : [await UnregisteredDefaultAsync(client, cancellationToken), .. entries];
    }

    /// <summary>Returns the dashboard at <paramref name="urlPath"/>, or null if there is none.</summary>
    public static async Task<DashboardRegistryEntry?> FindAsync(
        IHassClient client,
        string urlPath,
        CancellationToken cancellationToken
    )
    {
        var entries = await client.Lovelace.ListDashboardsAsync(cancellationToken);
        if (entries.FirstOrDefault(e => e.UrlPath == urlPath) is { } entry)
            return entry;
        return urlPath == DefaultUrlPath
            ? await UnregisteredDefaultAsync(client, cancellationToken)
            : null;
    }

    /// <summary>
    /// Returns the saved config of a dashboard that exists, or null if it has none yet.
    /// </summary>
    public static async Task<JsonElement?> GetConfigAsync(
        IHassClient client,
        string urlPath,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await client.Lovelace.GetConfigAsync(ConfigUrlPath(urlPath), cancellationToken);
        }
        catch (HassWebSocketException ex) when (ex.Code == ConfigNotFoundCode)
        {
            return null;
        }
    }

    // Home Assistant addresses the default dashboard as url_path null.
    public static string? ConfigUrlPath(string urlPath) =>
        urlPath == DefaultUrlPath ? null : urlPath;

    public static bool IsRegistered(DashboardRegistryEntry entry) => entry.Id.Length > 0;

    public static string NotFound(string urlPath) =>
        $"No dashboard with url_path '{urlPath}'. Run `haus dashboard list` to see them.";

    public static string NoSavedConfig(string urlPath) =>
        $"Dashboard '{urlPath}' has no saved config, so Home Assistant generates it from your entities. "
        + $"Save a config with `haus dashboard config save {urlPath} --from-file <PATH>`.";

    public static string NotRegistered(string urlPath) =>
        $"Dashboard '{urlPath}' has no settings of its own until its config is saved and Home Assistant restarted. "
        + $"Save a config with `haus dashboard config save {urlPath} --from-file <PATH>`, then run `haus hass restart`.";

    // Home Assistant gives the default dashboard a registry entry on the first start after its
    // config was saved, with this title and icon. Until then it has none.
    private static async Task<DashboardRegistryEntry> UnregisteredDefaultAsync(
        IHassClient client,
        CancellationToken cancellationToken
    )
    {
        var config = await GetConfigAsync(client, DefaultUrlPath, cancellationToken);
        return new DashboardRegistryEntry(
            Id: "",
            UrlPath: DefaultUrlPath,
            Title: "Overview",
            Icon: "mdi:view-dashboard",
            ShowInSidebar: true,
            RequireAdmin: false,
            Mode: config is null ? AutoGenMode : StorageMode
        );
    }
}
