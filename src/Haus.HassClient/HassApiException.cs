using System.Net;

namespace Haus.HassClient;

/// <summary>
/// A Home Assistant REST call that got an unsuccessful HTTP status.
/// The message is the response body, or the status line when the body is empty.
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
        return new HassApiException(
            response.StatusCode,
            string.IsNullOrWhiteSpace(body)
                ? $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}"
                : body
        );
    }
}
