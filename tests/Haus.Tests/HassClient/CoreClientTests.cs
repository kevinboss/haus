using System.Net;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class CoreClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CoreClient Client(HttpMessageHandler handler) =>
        new(new HassApiClient(new StubTokenProvider(), handler));

    [Fact]
    public async Task Restart_calls_the_homeassistant_restart_service()
    {
        var handler = StubHttpHandler.Json("[]");

        await Client(handler).RestartAsync(Ct);

        Assert.Equal(HttpMethod.Post, handler.Single.Method);
        Assert.Equal("/api/services/homeassistant/restart", handler.Single.PathAndQuery);
    }

    [Fact]
    public async Task Restart_succeeds_when_the_connection_drops()
    {
        await Client(new DroppingHttpHandler()).RestartAsync(Ct);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task Stop_succeeds_on_a_gateway_error(HttpStatusCode status)
    {
        await Client(new StubHttpHandler(status, "")).StopAsync(Ct);
    }

    [Fact]
    public async Task Restart_fails_on_other_errors()
    {
        var handler = new StubHttpHandler(HttpStatusCode.Unauthorized, "401: Unauthorized");

        var ex = await Assert.ThrowsAsync<HassApiException>(() => Client(handler).RestartAsync(Ct));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Equal("401: Unauthorized", ex.Message);
    }

    private sealed class DroppingHttpHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            throw new HttpRequestException(
                HttpRequestError.ResponseEnded,
                "An error occurred while sending the request."
            );
    }
}
