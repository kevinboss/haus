using Haus.HassClient;

namespace Haus.Commands.Integration;

/// <summary>Finds config entries by entry ID.</summary>
internal static class IntegrationLookup
{
    /// <summary>Returns the config entry with <paramref name="entryId"/>, or null if there is none.</summary>
    public static async Task<ConfigEntry?> FindAsync(
        IHassClient client,
        string entryId,
        CancellationToken cancellationToken
    )
    {
        var entries = await client.Integration.ListAsync(cancellationToken);
        return entries.FirstOrDefault(e => e.EntryId == entryId);
    }

    public static string NotFound(string entryId) =>
        $"Config entry not found: {entryId}. Run `haus integration list` to see them.";
}
