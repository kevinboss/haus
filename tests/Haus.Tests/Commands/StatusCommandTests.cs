using System.Net;
using System.Text.Json;
using Haus.Commands;
using Haus.HassClient;
using Haus.Tests.HassClient;
using Haus.Tests.Output;

namespace Haus.Tests.Commands;

[Collection(nameof(OutputHelperTests))]
public sealed class StatusCommandTests : IDisposable
{
    private const string ApiRunning = """{"message":"API running."}""";

    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
    private readonly StringWriter _out = new() { NewLine = "\n" };
    private readonly StringWriter _error = new() { NewLine = "\n" };

    public StatusCommandTests()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
    }

    private static async Task<int> ShowAsync(
        StatusCommand.Settings settings,
        HttpStatusCode configStatus,
        string configBody
    )
    {
        var tokens = new StubTokenProvider();
        var handler = new RouteHttpHandler(
            new Dictionary<string, (HttpStatusCode, string)>
            {
                ["/api/"] = (HttpStatusCode.OK, ApiRunning),
                ["/api/config"] = (configStatus, configBody),
            }
        );
        using var rest = new HassApiClient(tokens, handler);
        using var ws = new HassWebSocketClient(tokens);
        return await StatusCommand.ShowAsync(
            new global::Haus.HassClient.HassClient(rest, ws),
            settings,
            TestContext.Current.CancellationToken
        );
    }

    [Fact]
    public async Task Porcelain_shows_the_version_from_api_config()
    {
        var exitCode = await ShowAsync(
            new StatusCommand.Settings { Porcelain = true },
            HttpStatusCode.OK,
            """{"version":"2026.12.2"}"""
        );

        Assert.Equal(0, exitCode);
        Assert.Equal("version\t2026.12.2\nmessage\tAPI running.\n", _out.ToString());
    }

    [Fact]
    public async Task Json_shows_the_version_from_api_config()
    {
        await ShowAsync(
            new StatusCommand.Settings { Json = true },
            HttpStatusCode.OK,
            """{"version":"2026.12.2"}"""
        );

        using var json = JsonDocument.Parse(_out.ToString());
        Assert.Equal("2026.12.2", json.RootElement.GetProperty("version").GetString());
        Assert.Equal("API running.", json.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Failed_config_call_still_shows_the_api_message()
    {
        var exitCode = await ShowAsync(
            new StatusCommand.Settings { Porcelain = true },
            HttpStatusCode.Unauthorized,
            "{}"
        );

        Assert.Equal(0, exitCode);
        Assert.Equal("version\t\nmessage\tAPI running.\n", _out.ToString());
        Assert.Contains("/api/config", _error.ToString());
    }
}
