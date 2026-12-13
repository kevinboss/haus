namespace Haus.HassClient;

public interface IMatterClient
{
    Task CommissionAsync(
        string code,
        bool networkOnly,
        CancellationToken cancellationToken = default
    );
}

internal sealed class MatterClient(IHassWebSocketClient ws) : IMatterClient
{
    public Task CommissionAsync(
        string code,
        bool networkOnly,
        CancellationToken cancellationToken = default
    ) => ws.CommissionMatterDeviceAsync(code, networkOnly, cancellationToken);
}
