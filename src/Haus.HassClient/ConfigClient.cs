namespace Haus.HassClient;

public interface IConfigClient
{
    Task<CoreConfig> GetAsync(CancellationToken cancellationToken = default);
    Task<ConfigCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}

internal sealed class ConfigClient(IHassApiClient api) : IConfigClient
{
    public Task<CoreConfig> GetAsync(CancellationToken cancellationToken = default) =>
        api.GetCoreConfigAsync(cancellationToken);

    public Task<ConfigCheckResult> CheckAsync(CancellationToken cancellationToken = default) =>
        api.CheckConfigAsync(cancellationToken);
}
