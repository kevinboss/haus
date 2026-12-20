using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Haus.HassClient;

/// <summary>
/// A repository in the Marketplace (HACS before Home Assistant 2026.11). The fields after <see cref="Status"/> come only from
/// <see cref="IMarketplaceClient.GetAsync"/>, and are null in a list.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record MarketplaceRepository(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("full_name")] string FullName,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("domain")] string? Domain,
    [property: JsonPropertyName("installed")] bool Installed,
    [property: JsonPropertyName("installed_version")] string? InstalledVersion,
    [property: JsonPropertyName("available_version")] string? AvailableVersion,
    [property: JsonPropertyName("pending_upgrade")] bool PendingUpgrade,
    [property: JsonPropertyName("custom")] bool Custom,
    [property: JsonPropertyName("stars")] int Stars,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("beta")] bool? Beta = null,
    [property: JsonPropertyName("selected_tag")] string? SelectedTag = null,
    [property: JsonPropertyName("releases")] IReadOnlyList<string>? Releases = null,
    [property: JsonPropertyName("update_entity_id")] string? UpdateEntityId = null,
    [property: JsonPropertyName("local_path")] string? LocalPath = null
);
