namespace Haus.IntegrationTests;

public sealed class IntegrationCommandTests(HassFixture hass)
{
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

    [Fact]
    public async Task Add_inspects_template_menu_and_creates_a_sensor_with_step_data()
    {
        var inspect = await hass.SucceedsAsync("integration", "add", "template", "--json");
        Assert.Equal("menu", inspect.Json.GetProperty("type").GetString());
        Assert.Equal("user", inspect.Json.GetProperty("step_id").GetString());

        var created = await hass.SucceedsAsync(
            "integration",
            "add",
            "template",
            "--step-data",
            """user={"next_step_id":"sensor"}""",
            "--step-data",
            """sensor={"name":"Test Battery","state":"{{ 42 }}"}""",
            "--json"
        );
        var entryId = created.Json.GetProperty("entry_id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(entryId));
        try
        {
            Assert.Equal("template", created.Json.GetProperty("domain").GetString());
            Assert.Equal("Test Battery", created.Json.GetProperty("title").GetString());
            var entities = created
                .Json.GetProperty("entity_ids")
                .EnumerateArray()
                .Select(e => e.GetString())
                .ToList();
            Assert.Contains("sensor.test_battery", entities);
        }
        finally
        {
            await hass.HausAsync("integration", "delete", entryId!);
        }
    }

    [Fact]
    public async Task Add_steps_through_template_with_start_and_flow()
    {
        var start = await hass.SucceedsAsync("integration", "add", "template", "--start", "--json");
        Assert.Equal("menu", start.Json.GetProperty("type").GetString());
        var flow = start.Json.GetProperty("flow_id").GetString()!;

        var form = await hass.SucceedsAsync(
            "integration",
            "add",
            "template",
            "--flow",
            flow,
            "--data",
            """{"next_step_id":"sensor"}""",
            "--json"
        );
        Assert.Equal("form", form.Json.GetProperty("type").GetString());
        Assert.Equal("sensor", form.Json.GetProperty("step_id").GetString());

        var created = await hass.SucceedsAsync(
            "integration",
            "add",
            "template",
            "--flow",
            flow,
            "--data",
            """{"name":"Stepped Sensor","state":"{{ 1 }}"}""",
            "--json"
        );
        var entryId = created.Json.GetProperty("entry_id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(entryId));
        try
        {
            var entities = created
                .Json.GetProperty("entity_ids")
                .EnumerateArray()
                .Select(e => e.GetString())
                .ToList();
            Assert.Contains("sensor.stepped_sensor", entities);
        }
        finally
        {
            await hass.HausAsync("integration", "delete", entryId!);
        }
    }

    [Fact]
    public async Task Add_explains_a_flow_that_is_gone()
    {
        var run = await hass.HausAsync("integration", "add", "template", "--flow", "no_such_flow");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains("No open config flow no_such_flow.", run.Text, StringComparison.Ordinal);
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
