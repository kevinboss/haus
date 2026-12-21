using System.Text.Json;

namespace Haus.HassClient;

/// <summary>
/// A Home Assistant WebSocket command that failed. <see cref="Code"/> is Home Assistant's
/// error code, such as <c>not_found</c> or <c>timeout</c>, and <see cref="Command"/> is the
/// type of the command that failed, such as <c>supervisor/api</c>.
/// </summary>
public sealed class HassWebSocketException(string? code, string message, string? command = null)
    : InvalidOperationException(message)
{
    public const string NotFoundCode = "not_found";
    public const string TimeoutCode = "timeout";
    public const string UnknownCommandCode = "unknown_command";

    private const string UnknownError = "Unknown error";

    public string? Code { get; } = code;

    public string? Command { get; } = command;

    internal static HassWebSocketException FromError(JsonElement? error, string? command = null)
    {
        if (error is not { ValueKind: JsonValueKind.Object } e)
            return new HassWebSocketException(null, UnknownError, command);

        var code = e.TryGetProperty("code", out var c) ? c.GetString() : null;
        var message = e.TryGetProperty("message", out var m) ? m.GetString() : null;
        return new HassWebSocketException(code, message ?? UnknownError, command);
    }
}
