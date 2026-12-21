namespace Haus.IntegrationTests;

public sealed class IntegrationCommandTests(HassFixture hass)
{
    [Fact]
    public async Task Reload_fails_on_an_unknown_entry()
    {
        var run = await hass.HausAsync("integration", "reload", "no_such_entry");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "Config entry not found: no_such_entry. Run `haus integration list` to see them.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Diagnostics_names_an_integration_that_has_none()
    {
        var run = await hass.HausAsync("integration", "diagnostics", await EntryIdAsync("sun"));

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "The sun integration has no diagnostics.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Reload_refuses_a_disabled_entry()
    {
        var sun = await EntryIdAsync("sun");
        await hass.HausAsync("integration", "disable", sun);
        try
        {
            var run = await hass.HausAsync("integration", "reload", sun);

            Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
            Assert.Contains(
                $"{sun} is disabled, so there is nothing to reload.",
                run.Text,
                StringComparison.Ordinal
            );
        }
        finally
        {
            await hass.HausAsync("integration", "enable", sun);
        }
    }

    [Fact]
    public async Task Configure_goes_through_the_demo_options_one_step_per_call()
    {
        var demo = await EntryIdAsync("demo");

        var start = await hass.HausAsync("integration", "configure", demo, "--start", "--json");
        Assert.True(start.ExitCode == ExitCodes.Success, start.ToString());
        Assert.Equal("options_1", start.Json.GetProperty("step_id").GetString());
        var flow = start.Json.GetProperty("flow_id").GetString()!;

        var rejected = await Continue(demo, flow, """{"int":"not a number"}""");
        Assert.True(rejected.ExitCode == ExitCodes.Failure, rejected.ToString());
        Assert.Contains(
            $"The flow is still open: submit again with --flow {flow}.",
            rejected.Text,
            StringComparison.Ordinal
        );

        var second = await Continue(demo, flow, """{"int":17}""");
        Assert.True(second.ExitCode == ExitCodes.Success, second.ToString());
        Assert.Equal("options_2", second.Json.GetProperty("step_id").GetString());

        var saved = await Continue(demo, flow, "{}");
        Assert.True(saved.ExitCode == ExitCodes.Success, saved.ToString());
    }

    [Fact]
    public async Task Configure_explains_a_flow_that_is_gone()
    {
        var demo = await EntryIdAsync("demo");

        var run = await hass.HausAsync("integration", "configure", demo, "--flow", "no_such_flow");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains("No open options flow no_such_flow.", run.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_pending_flow_step_names_itself_in_porcelain()
    {
        var kitchenSink = await EntryIdAsync("kitchen_sink");

        var run = await hass.SucceedsAsync("integration", "reauth", kitchenSink, "--porcelain");

        Assert.Equal(
            "step_id\treauth_confirm\ntype\tform\n\nFIELD\tTYPE\tDEFAULT\tREQUIRED\n",
            run.Out
        );
    }

    private Task<HausRun> Continue(string entry, string flow, string data) =>
        hass.HausAsync("integration", "configure", entry, "--flow", flow, "--data", data, "--json");

    private async Task<string> EntryIdAsync(string domain)
    {
        var list = await hass.HausAsync("integration", "list", "--json");
        return list
            .Json.EnumerateArray()
            .Single(e => e.GetProperty("domain").GetString() == domain)
            .GetProperty("entry_id")
            .GetString()!;
    }
}
