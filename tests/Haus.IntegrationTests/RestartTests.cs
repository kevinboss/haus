using System.Text.Json;

namespace Haus.IntegrationTests;

public sealed class RestartTests(HassFixture hass)
{
    [Fact]
    public async Task Restart_with_wait_returns_once_home_assistant_is_back()
    {
        var run = await hass.HausAsync("hass", "restart", "--wait", "2m", "--json");

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        Assert.True(run.Json.GetProperty("elapsed_seconds").GetInt32() >= 0, run.ToString());
        Assert.Equal(JsonValueKind.Array, run.Json.GetProperty("failed_entries").ValueKind);
    }
}
