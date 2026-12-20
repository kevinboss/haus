using System.Net;
using System.Text.Json;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Commands;

/// <summary>
/// A domain whose commands take one of its entity IDs as their argument, such as
/// <c>automation.morning_routine</c>, with the errors for an ID of another domain or one
/// Home Assistant doesn't know. <see cref="Platform"/> is the entity registry platform of
/// the entities Home Assistant loads from the domain's YAML file.
/// </summary>
internal sealed record EntityKind(string Domain, string Article, string Platform)
{
    public static readonly EntityKind Automation = new("automation", "an", "automation");
    public static readonly EntityKind Scene = new("scene", "a", "homeassistant");
    public static readonly EntityKind Script = new("script", "a", "script");

    private const int RegistrationAttempts = 25;
    private static readonly TimeSpan RegistrationPoll = TimeSpan.FromMilliseconds(200);

    private string Hint => $"Run `haus {Domain} list` to see them.";

    private string ConfigFile => $"{Domain}s.yaml";

    public ValidationResult Validate(string entityId) =>
        entityId.StartsWith($"{Domain}.", StringComparison.Ordinal)
            ? ValidationResult.Success()
            : ValidationResult.Error($"{entityId} is not {Article} {Domain}. {Hint}");

    /// <summary>Like <see cref="Validate"/>, but also takes an ID without any domain.</summary>
    public ValidationResult ValidateOptionalDomain(string entityId) =>
        entityId.Contains('.', StringComparison.Ordinal)
            ? Validate(entityId)
            : ValidationResult.Success();

    public string NotFound(string entityId) =>
        $"{char.ToUpperInvariant(Domain[0])}{Domain[1..]} not found: {entityId}. {Hint}";

    public string NotLoaded(string id) =>
        $"Saved {Domain} {id} to {ConfigFile}, but Home Assistant has not loaded it. "
        + $"Check that configuration.yaml has `{Domain}: !include {ConfigFile}`, "
        + $"then run `haus hass reload {Domain}`.";

    /// <summary>
    /// Waits for the registry entry of the entity Home Assistant loads from a config it just
    /// saved, and returns null if none turns up within five seconds.
    /// </summary>
    public async Task<EntityRegistryEntry?> WaitForEntityAsync(
        IHassClient client,
        string uniqueId,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 0; attempt < RegistrationAttempts; attempt++)
        {
            var entries = await client.EntityRegistry.ListAsync(cancellationToken);
            var entry = entries.SingleOrDefault(e =>
                e.Platform == Platform && e.UniqueId == uniqueId
            );
            if (entry is not null)
                return entry;
            await Task.Delay(RegistrationPoll, cancellationToken);
        }
        return null;
    }

    public static async Task<bool> ExistsAsync(
        IHassClient client,
        string entityId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await client.States.GetAsync<JsonElement>(entityId, cancellationToken);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
