using System.Net;
using System.Text.Json;

namespace Haus.HassClient;

/// <summary>
/// A Home Assistant REST call that got an unsuccessful HTTP status.
/// The message is the extracted JSON <c>message</c> field, the raw response body,
/// or the status line when the body is empty.
/// </summary>
public sealed class HassApiException(HttpStatusCode statusCode, string message)
    : InvalidOperationException(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    internal static async Task<HassApiException> FromResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var message = ExtractMessage(body);
        return new HassApiException(
            response.StatusCode,
            string.IsNullOrWhiteSpace(message)
                ? $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}"
                : message
        );
    }

    private static string ExtractMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return body;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (
                doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("message", out var msg)
                && msg.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(msg.GetString())
            )
                return msg.GetString()!;
        }
        catch (JsonException) { }

        return body;
    }
}
