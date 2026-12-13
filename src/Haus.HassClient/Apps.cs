using System.Text.Json;
using System.Text.Json.Serialization;

namespace Haus.HassClient;

public sealed record AppSummary(
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("version_latest")] string? VersionLatest,
    [property: JsonPropertyName("update_available")] bool UpdateAvailable
);

public sealed record AppInfo(
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("version_latest")] string? VersionLatest,
    [property: JsonPropertyName("update_available")] bool UpdateAvailable,
    [property: JsonPropertyName("boot")] string? Boot,
    [property: JsonPropertyName("options")] JsonElement Options
);

public enum AppAction
{
    Start,
    Stop,
    Restart,
}
