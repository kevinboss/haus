using System.Net;
using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class HassApiClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HassApiClient Client(
        StubHttpHandler handler,
        StubTokenProvider? tokens = null
    ) => new(tokens ?? new StubTokenProvider(), handler);

    [Fact]
    public async Task Get_sends_the_bearer_token_to_the_configured_instance()
    {
        var handler = StubHttpHandler.Json("""{"message":"API running."}""");
        using var client = Client(handler, new StubTokenProvider("http://ha.test:8123/"));

        var status = await client.GetApiStatusAsync(Ct);

        Assert.Equal("API running.", status.Message);
        Assert.Equal(HttpMethod.Get, handler.Single.Method);
        Assert.Equal("http://ha.test:8123/api/", handler.Single.Uri.AbsoluteUri);
        Assert.Equal("Bearer token-1", handler.Single.Authorization);
    }

    [Fact]
    public async Task Core_config_reads_the_version_from_api_config()
    {
        var handler = StubHttpHandler.Json(
            """{"location_name":"Home","version":"2026.12.2","state":"RUNNING"}"""
        );
        using var client = Client(handler);

        var config = await client.GetCoreConfigAsync(Ct);

        Assert.Equal("2026.12.2", config.Version);
        Assert.Equal("RUNNING", config.State);
        Assert.Equal(HttpMethod.Get, handler.Single.Method);
        Assert.Equal("/api/config", handler.Single.PathAndQuery);
    }

    [Fact]
    public async Task Each_request_uses_the_current_token()
    {
        var handler = StubHttpHandler.Json("""{"message":"API running."}""");
        var tokens = new StubTokenProvider();
        using var client = Client(handler, tokens);

        await client.GetApiStatusAsync(Ct);
        tokens.Token = "token-2";
        await client.GetApiStatusAsync(Ct);

        Assert.Equal(
            ["Bearer token-1", "Bearer token-2"],
            handler.Requests.Select(r => r.Authorization)
        );
    }

    [Fact]
    public async Task Entity_ids_are_escaped_in_the_path()
    {
        var handler = StubHttpHandler.Json("{}");
        using var client = Client(handler);

        await client.GetStateAsync<JsonElement>("sensor.a b/c", Ct);

        Assert.Equal("/api/states/sensor.a%20b%2Fc", handler.Single.PathAndQuery);
    }

    [Fact]
    public async Task List_states_deserializes_the_state_array()
    {
        var handler = StubHttpHandler.Json(
            """
            [
              {"entity_id":"light.kitchen","state":"on"},
              {"entity_id":"sun.sun","state":"below_horizon"}
            ]
            """
        );
        using var client = Client(handler);

        var states = await client.ListStatesAsync<JsonElement>(Ct);

        Assert.Equal("/api/states", handler.Single.PathAndQuery);
        Assert.Equal(
            ["light.kitchen", "sun.sun"],
            states.Select(s => s.GetProperty("entity_id").GetString())
        );
    }

    [Fact]
    public async Task Get_throws_when_the_response_is_json_null()
    {
        using var client = Client(StubHttpHandler.Json("null"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetApiStatusAsync(Ct)
        );

        Assert.Equal("Empty response from Home Assistant API.", ex.Message);
    }

    [Fact]
    public async Task Get_surfaces_the_status_code_of_a_failed_request()
    {
        var handler = new StubHttpHandler(HttpStatusCode.NotFound, """{"message":"not found"}""");
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetStateAsync<JsonElement>("light.missing", Ct)
        );

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Call_service_posts_the_data_with_its_keys_unchanged()
    {
        var handler = StubHttpHandler.Json("[]");
        using var client = Client(handler);
        var data = new Dictionary<string, object>
        {
            ["entity_id"] = "light.kitchen",
            ["colorTemp"] = 300,
        };

        await client.CallServiceAsync("light", "turn_on", data, Ct);

        Assert.Equal(HttpMethod.Post, handler.Single.Method);
        Assert.Equal("/api/services/light/turn_on", handler.Single.PathAndQuery);
        Assert.Equal("""{"entity_id":"light.kitchen","colorTemp":300}""", handler.Single.Body);
    }

    [Fact]
    public async Task Post_without_data_sends_an_empty_object()
    {
        var handler = StubHttpHandler.Json("[]");
        using var client = Client(handler);

        await client.CallServiceAsync("homeassistant", "restart", cancellationToken: Ct);

        Assert.Equal("{}", handler.Single.Body);
    }

    [Fact]
    public async Task Post_error_carries_the_response_body()
    {
        var handler = new StubHttpHandler(
            HttpStatusCode.BadRequest,
            """{"message":"Service light.fly not found."}"""
        );
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<HassApiException>(() =>
            client.CallServiceAsync("light", "fly", cancellationToken: Ct)
        );

        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Equal("""{"message":"Service light.fly not found."}""", ex.Message);
    }

    [Fact]
    public async Task Post_error_without_a_body_falls_back_to_the_status_line()
    {
        using var client = Client(new StubHttpHandler(HttpStatusCode.BadGateway, ""));

        var ex = await Assert.ThrowsAsync<HassApiException>(() =>
            client.CallServiceAsync("light", "turn_on", cancellationToken: Ct)
        );

        Assert.Equal(HttpStatusCode.BadGateway, ex.StatusCode);
        Assert.Equal("HTTP 502 Bad Gateway", ex.Message);
    }

    [Fact]
    public async Task Render_template_returns_the_response_text_as_is()
    {
        var handler = StubHttpHandler.Json("21.5");
        using var client = Client(handler);

        var rendered = await client.RenderTemplateAsync(
            "{{ states('sensor.temp') }}",
            cancellationToken: Ct
        );

        Assert.Equal("21.5", rendered);
        Assert.Equal("/api/template", handler.Single.PathAndQuery);
        using var body = JsonDocument.Parse(handler.Single.Body!);
        Assert.Equal(
            "{{ states('sensor.temp') }}",
            body.RootElement.GetProperty("template").GetString()
        );
        Assert.False(body.RootElement.TryGetProperty("variables", out _));
    }

    [Fact]
    public async Task Render_template_sends_variables_when_given()
    {
        var handler = StubHttpHandler.Json("kitchen");
        using var client = Client(handler);

        await client.RenderTemplateAsync(
            "{{ room }}",
            new Dictionary<string, object> { ["room"] = "kitchen" },
            Ct
        );

        using var body = JsonDocument.Parse(handler.Single.Body!);
        Assert.Equal(
            "kitchen",
            body.RootElement.GetProperty("variables").GetProperty("room").GetString()
        );
    }

    [Fact]
    public async Task Delete_state_throws_on_a_failed_request()
    {
        var handler = new StubHttpHandler(HttpStatusCode.NotFound, "");
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.DeleteStateAsync("sensor.gone", Ct)
        );

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Equal(HttpMethod.Delete, handler.Single.Method);
        Assert.Equal("/api/states/sensor.gone", handler.Single.PathAndQuery);
    }

    [Fact]
    public async Task History_request_has_the_period_in_the_path_and_the_entities_as_filter()
    {
        var handler = StubHttpHandler.Json(
            """
            [[
              {"entity_id":"sensor.temp","state":"21.5","last_changed":"2026-01-02T03:04:05+00:00"},
              {"state":"21.7","last_changed":"2026-01-02T03:14:05+00:00"}
            ]]
            """
        );
        using var client = Client(handler);
        var start = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var history = await client.GetHistoryAsync(
            start,
            ["sensor.temp", "sensor.humidity"],
            start.AddHours(1),
            includeAttributes: false,
            Ct
        );

        Assert.Equal(
            "/api/history/period/2026-01-02T03%3A04%3A05.0000000%2B00%3A00"
                + "?filter_entity_id=sensor.temp%2Csensor.humidity"
                + "&end_time=2026-01-02T04%3A04%3A05.0000000%2B00%3A00"
                + "&minimal_response&no_attributes",
            handler.Single.PathAndQuery
        );
        var states = Assert.Single(history);
        Assert.Equal(["21.5", "21.7"], states.Select(s => s.State));
        Assert.Null(states[1].EntityId);
    }

    [Fact]
    public async Task History_request_keeps_attributes_by_default()
    {
        var handler = StubHttpHandler.Json("[]");
        using var client = Client(handler);

        await client.GetHistoryAsync(
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            ["sensor.temp"],
            cancellationToken: Ct
        );

        Assert.Equal(
            "/api/history/period/2026-01-02T03%3A04%3A05.0000000%2B00%3A00"
                + "?filter_entity_id=sensor.temp",
            handler.Single.PathAndQuery
        );
    }

    [Fact]
    public async Task Logbook_request_has_no_query_without_filters()
    {
        var handler = StubHttpHandler.Json("[]");
        using var client = Client(handler);

        await client.ListLogbookEntriesAsync(
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)),
            cancellationToken: Ct
        );

        Assert.Equal(
            "/api/logbook/2026-01-02T03%3A04%3A05.0000000%2B01%3A00",
            handler.Single.PathAndQuery
        );
    }

    [Fact]
    public async Task Logbook_request_filters_by_entity()
    {
        var handler = StubHttpHandler.Json(
            """
            [{"when":"2026-01-02T03:04:05.123456+00:00","name":"Kitchen","state":"on","entity_id":"light.kitchen"}]
            """
        );
        using var client = Client(handler);

        var entries = await client.ListLogbookEntriesAsync(
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            "light.kitchen",
            cancellationToken: Ct
        );

        Assert.EndsWith("?entity=light.kitchen", handler.Single.PathAndQuery);
        var entry = Assert.Single(entries);
        Assert.Equal("light.kitchen", entry.EntityId);
        Assert.Equal("on", entry.State);
        Assert.Null(entry.Message);
    }
}
