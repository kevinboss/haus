using System.Net;
using System.Text;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

internal sealed record SentRequest(HttpMethod Method, Uri Uri, string? Authorization, string? Body)
{
    public string PathAndQuery => Uri.PathAndQuery;
}

internal sealed class StubHttpHandler(HttpStatusCode status, string body) : HttpMessageHandler
{
    public List<SentRequest> Requests { get; } = [];

    public SentRequest Single => Assert.Single(Requests);

    public static StubHttpHandler Json(string body) => new(HttpStatusCode.OK, body);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var sent = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(
            new SentRequest(
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                sent
            )
        );
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }
}

internal sealed class RouteHttpHandler(
    IReadOnlyDictionary<string, (HttpStatusCode Status, string Body)> routes
) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var (status, body) = routes[request.RequestUri!.AbsolutePath];
        return Task.FromResult(
            new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            }
        );
    }
}

internal sealed class StubTokenProvider(string url = "http://ha.test:8123") : ITokenProvider
{
    public string Token { get; set; } = "token-1";

    public Task<(string Url, string AccessToken)> GetAccessTokenAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult((url, Token));
}
