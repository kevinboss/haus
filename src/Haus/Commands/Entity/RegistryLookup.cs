using Haus.HassClient;

namespace Haus.Commands.Entity;

/// <summary>Finds entries in Home Assistant's entity registry.</summary>
internal static class RegistryLookup
{
    /// <summary>Returns the registry entry of <paramref name="entityId"/>, or null if there is none.</summary>
    public static async Task<EntityRegistryEntry?> FindAsync(
        IHassClient client,
        string entityId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await client.EntityRegistry.GetAsync(entityId, cancellationToken);
        }
        catch (HassWebSocketException ex) when (ex.Code == HassWebSocketException.NotFoundCode)
        {
            return null;
        }
    }

    public static string NotFound(string entityId) =>
        $"Entity not found in the registry: {entityId}. Run `haus entity list` to see them.";
}
