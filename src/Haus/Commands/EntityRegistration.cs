using Haus.HassClient;

namespace Haus.Commands;

internal static class EntityRegistration
{
    private const int Attempts = 25;
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Waits for the registry entry of the entity Home Assistant creates for
    /// <paramref name="uniqueId"/> on <paramref name="platform"/>, and returns null if none
    /// turns up within five seconds.
    /// </summary>
    public static async Task<EntityRegistryEntry?> WaitAsync(
        IHassClient client,
        string platform,
        string uniqueId,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var entries = await client.EntityRegistry.ListAsync(cancellationToken);
            var entry = entries.SingleOrDefault(e =>
                e.Platform == platform && e.UniqueId == uniqueId
            );
            if (entry is not null)
                return entry;
            await Task.Delay(Poll, cancellationToken);
        }
        return null;
    }
}
