using System.Text.Json;

namespace Haus.HassClient;

/// <summary>
/// A Home Assistant WebSocket command that failed. <see cref="Code"/> is Home Assistant's
/// error code, such as <c>not_found</c> or <c>timeout</c>.
/// </summary>
public sealed class HassWebSocketException(string? code, string message)
    : InvalidOperationException(message)
{
    public const string TimeoutCode = "timeout";

    private const string UnknownError = "Unknown error";

    public string? Code { get; } = code;

    internal static HassWebSocketException FromError(JsonElement? error)
    {
        if (error is not { ValueKind: JsonValueKind.Object } e)
            return new HassWebSocketException(null, UnknownError);

        var code = e.TryGetProperty("code", out var c) ? c.GetString() : null;
        var message = e.TryGetProperty("message", out var m) ? m.GetString() : null;
        return new HassWebSocketException(code, message ?? UnknownError);
    }
}
