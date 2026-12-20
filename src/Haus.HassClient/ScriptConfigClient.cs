using System.Text.Json;

namespace Haus.HassClient;

public interface IScriptConfigClient
{
    Task<T> GetAsync<T>(string objectId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string objectId, CancellationToken cancellationToken = default);
    Task SaveAsync(string objectId, object config, CancellationToken cancellationToken = default);
    Task DeleteAsync(string objectId, CancellationToken cancellationToken = default);
}

internal sealed class ScriptConfigClient(IHassApiClient api) : IScriptConfigClient
{
    public Task<bool> ExistsAsync(string objectId, CancellationToken cancellationToken = default) =>
        Lookup.FindsAsync(() => GetAsync<JsonElement>(objectId, cancellationToken));

    public Task<T> GetAsync<T>(string objectId, CancellationToken cancellationToken = default) =>
        api.GetScriptConfigAsync<T>(objectId, cancellationToken);

    public Task SaveAsync(
        string objectId,
        object config,
        CancellationToken cancellationToken = default
    ) => api.SaveScriptConfigAsync(objectId, config, cancellationToken);

    public Task DeleteAsync(string objectId, CancellationToken cancellationToken = default) =>
        api.DeleteScriptConfigAsync(objectId, cancellationToken);
}
