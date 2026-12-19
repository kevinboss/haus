using System.Net;

namespace Haus.HassClient;

public interface ICoreClient
{
    /// <summary>
    /// Asks Home Assistant to restart. Returns once the request is accepted, including when
    /// Home Assistant drops the connection while shutting down.
    /// </summary>
    Task RestartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks Home Assistant to stop. Returns once the request is accepted, including when
    /// Home Assistant drops the connection while shutting down.
    /// </summary>
    Task StopAsync(CancellationToken cancellationToken = default);
}

internal sealed class CoreClient(IHassApiClient api) : ICoreClient
{
    private const string Domain = "homeassistant";

    public Task RestartAsync(CancellationToken cancellationToken = default) =>
        RequestShutdownAsync("restart", cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        RequestShutdownAsync("stop", cancellationToken);

    private async Task RequestShutdownAsync(string service, CancellationToken cancellationToken)
    {
        try
        {
            await api.CallServiceAsync(Domain, service, null, cancellationToken);
        }
        catch (Exception ex) when (IsShutdownDisconnect(ex)) { }
    }

    // Home Assistant shuts down before it answers, so the call ends with a dropped connection,
    // or with a gateway error when a reverse proxy sits in front of it.
    private static bool IsShutdownDisconnect(Exception ex) =>
        ex switch
        {
            HttpRequestException { StatusCode: null } => true,
            HassApiException { StatusCode: var status } => status
                is HttpStatusCode.BadGateway
                    or HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.GatewayTimeout,
            _ => false,
        };
}
