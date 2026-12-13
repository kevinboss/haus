using System.Text.Json;

namespace Haus.HassClient;

public interface IAppsClient
{
    Task<IReadOnlyList<AppSummary>> ListAsync(CancellationToken cancellationToken = default);
    Task<AppInfo> GetAsync(string slug, CancellationToken cancellationToken = default);
    Task<JsonElement> SetOptionsAsync(
        string slug,
        IReadOnlyDictionary<string, JsonElement> changes,
        CancellationToken cancellationToken = default
    );
    Task RunAsync(string slug, AppAction action, CancellationToken cancellationToken = default);
}

internal sealed class AppsClient(IHassWebSocketClient ws) : IAppsClient
{
    private const string Get = "get";
    private const string Post = "post";
    private const int LifecycleTimeoutSeconds = 300;

    public async Task<IReadOnlyList<AppSummary>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await ws.CallSupervisorAsync(
            "/addons",
            Get,
            cancellationToken: cancellationToken
        );
        return result.TryGetProperty("addons", out var addons)
            ? addons.Deserialize<List<AppSummary>>(HassJsonOptions.Default) ?? []
            : [];
    }

    public async Task<AppInfo> GetAsync(string slug, CancellationToken cancellationToken = default)
    {
        var result = await ws.CallSupervisorAsync(
            $"/addons/{slug}/info",
            Get,
            cancellationToken: cancellationToken
        );
        return result.Deserialize<AppInfo>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException($"Empty response for app {slug}.");
    }

    public async Task<JsonElement> SetOptionsAsync(
        string slug,
        IReadOnlyDictionary<string, JsonElement> changes,
        CancellationToken cancellationToken = default
    )
    {
        var current = await GetAsync(slug, cancellationToken);
        var merged =
            current.Options.ValueKind == JsonValueKind.Object
                ? current.Options.EnumerateObject().ToDictionary(p => p.Name, p => p.Value)
                : [];
        foreach (var (key, value) in changes)
            merged[key] = value;

        await ws.CallSupervisorAsync(
            $"/addons/{slug}/options",
            Post,
            new { options = merged },
            cancellationToken: cancellationToken
        );
        return JsonSerializer.SerializeToElement(merged);
    }

    public Task RunAsync(
        string slug,
        AppAction action,
        CancellationToken cancellationToken = default
    ) =>
        ws.CallSupervisorAsync(
            $"/addons/{slug}/{action.ToString().ToLowerInvariant()}",
            Post,
            timeoutSeconds: LifecycleTimeoutSeconds,
            cancellationToken: cancellationToken
        );
}
