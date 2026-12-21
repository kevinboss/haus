using System.Net;
using System.Text.Json;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Commands;

/// <summary>
/// A domain whose commands take one of its entity IDs as their argument, such as
/// <c>automation.morning_routine</c>, with the errors for an ID of another domain or one
/// Home Assistant doesn't know. <see cref="Platform"/> is the entity registry platform of
/// the entities Home Assistant loads from the domain's YAML file, for domains whose configs
/// haus saves.
/// </summary>
internal sealed record EntityKind(string Domain, string Article, string? Platform = null)
{
    public static readonly EntityKind Automation = new("automation", "an", "automation");
    public static readonly EntityKind Scene = new("scene", "a", "homeassistant");
    public static readonly EntityKind Script = new("script", "a", "script");
    public static readonly EntityKind Update = new("update", "an");
    public static readonly EntityKind Zone = new("zone", "a");

    private string Hint => $"Run `haus {Domain} list` to see them.";

    private string ConfigFile => $"{Domain}s.yaml";

    public string? Validate(string entityId) =>
        entityId.StartsWith($"{Domain}.", StringComparison.Ordinal)
            ? null
            : $"{entityId} is not {Article} {Domain}. {Hint}";

    /// <summary>Like <see cref="Validate"/>, but also takes an ID without any domain.</summary>
    public string? ValidateOptionalDomain(string entityId) =>
        entityId.Contains('.', StringComparison.Ordinal) ? Validate(entityId) : null;

    public string NotFound(string entityId) =>
        $"{char.ToUpperInvariant(Domain[0])}{Domain[1..]} not found: {entityId}. {Hint}";

    public string NoConfig(string entityId) =>
        $"{entityId} is not stored in {ConfigFile}, so haus can't read or change its config. "
        + "It is set up in YAML elsewhere or by an integration.";

    /// <summary>An error message if <paramref name="entityId"/> has no domain.</summary>
    public static string? ValidateEntityId(string entityId) =>
        entityId.Contains('.', StringComparison.Ordinal)
            ? null
            : $"{entityId} is not an entity ID. Entity IDs look like light.kitchen.";

    public static string EntityNotFound(string entityId) =>
        $"Entity not found: {entityId}. Run `haus state list` to see them.";

    public string NotLoaded(string id) =>
        $"Saved {Domain} {id} to {ConfigFile}, but Home Assistant has not loaded it. "
        + $"Check that configuration.yaml has `{Domain}: !include {ConfigFile}`, "
        + $"then run `haus hass reload {Domain}`.";

    /// <summary>
    /// Waits for the registry entry of the entity Home Assistant loads from a config it just
    /// saved, and returns null if none turns up within five seconds.
    /// </summary>
    public Task<EntityRegistryEntry?> WaitForEntityAsync(
        IHassClient client,
        string uniqueId,
        CancellationToken cancellationToken
    ) =>
        EntityRegistration.WaitAsync(
            client,
            Platform ?? throw new InvalidOperationException($"haus saves no {Domain} configs."),
            uniqueId,
            cancellationToken
        );

    public static async Task<bool> ExistsAsync(
        IHassClient client,
        string entityId,
        CancellationToken cancellationToken
    ) => await FindStateAsync<JsonElement?>(client, entityId, cancellationToken) is not null;

    /// <summary>Reads the state of <paramref name="entityId"/>, or returns null if Home Assistant has no such entity.</summary>
    public static async Task<T?> FindStateAsync<T>(
        IHassClient client,
        string entityId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await client.States.GetAsync<T>(entityId, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }
    }
}
