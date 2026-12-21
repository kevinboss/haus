namespace Haus.IntegrationTests;

public sealed class LifecycleTests(HassFixture hass)
{
    private const string Automation = "automation.lifecycle_auto";

    private static string AutomationConfig(string alias) =>
        $$"""{"alias":"{{alias}}","triggers":[{"trigger":"event","event_type":"lifecycle_auto"}],"actions":[{"event":"lifecycle_auto_ran"}]}""";

    [Fact]
    public async Task Automation_goes_through_create_switch_trace_update_and_delete()
    {
        var created = await hass.SucceedsAsync(
            "automation",
            "create",
            "--json",
            "--config-id",
            "lifecycle_auto",
            "--data",
            AutomationConfig("Lifecycle auto")
        );
        Assert.Equal(Automation, created.Json.GetProperty("entity_id").GetString());

        Assert.Equal("off", await SwitchAsync("disable"));
        Assert.Equal("on", await SwitchAsync("enable"));
        Assert.Equal("off", await SwitchAsync("toggle"));
        Assert.Equal("on", await SwitchAsync("toggle"));

        await hass.SucceedsAsync("event", "fire", "lifecycle_auto");
        Assert.Equal("finished", await LastTraceAsync());
        var last = await hass.SucceedsAsync("automation", "trace", Automation, "--last", "--json");
        Assert.StartsWith("{\n  \"", last.Out, StringComparison.Ordinal);

        await hass.SucceedsAsync(
            "automation",
            "update",
            Automation,
            "--data",
            AutomationConfig("Lifecycle auto 2")
        );
        var got = await hass.SucceedsAsync("automation", "get", Automation, "--json");
        Assert.Equal("Lifecycle auto 2", got.Json.GetProperty("alias").GetString());
        var porcelain = await hass.SucceedsAsync("automation", "get", Automation, "--porcelain");
        Assert.Contains("alias\tLifecycle auto 2", porcelain.Lines);

        var list = await hass.SucceedsAsync("automation", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith($"{Automation}\tLifecycle auto 2\ton\t", StringComparison.Ordinal)
        );

        var deleted = await hass.SucceedsAsync("automation", "delete", Automation, "--json");
        Assert.Equal(Automation, deleted.Json.GetProperty("entity_id").GetString());

        var gone = await hass.HausAsync("automation", "get", Automation);
        Assert.True(gone.ExitCode == ExitCodes.Failure, gone.ToString());
    }

    [Fact]
    public async Task Script_goes_through_create_update_run_and_delete()
    {
        const string script = "script.lifecycle_script";
        await hass.SucceedsAsync(
            "script",
            "create",
            "--object-id",
            "lifecycle_script",
            "--data",
            """{"alias":"Lifecycle script","sequence":[{"event":"lifecycle_script_ran"}]}"""
        );

        var updated = await hass.SucceedsAsync(
            "script",
            "update",
            script,
            "--json",
            "--data",
            """{"alias":"Lifecycle script 2","sequence":[{"event":"lifecycle_script_ran"}]}"""
        );
        Assert.Equal("updated", updated.Json.GetProperty("action").GetString());

        var got = await hass.SucceedsAsync("script", "get", script, "--json");
        Assert.Equal("Lifecycle script 2", got.Json.GetProperty("alias").GetString());

        await hass.SucceedsAsync("service", "call", script);

        var list = await hass.SucceedsAsync("script", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith($"{script}\tLifecycle script 2\t", StringComparison.Ordinal)
        );

        var deleted = await hass.SucceedsAsync("script", "delete", script, "--json");
        Assert.Equal(script, deleted.Json.GetProperty("entity_id").GetString());
    }

    [Fact]
    public async Task Scene_goes_through_create_update_activate_and_delete()
    {
        const string scene = "scene.lifecycle_scene";
        await hass.SucceedsAsync(
            "scene",
            "create",
            "--config-id",
            "lifecycle_scene",
            "--data",
            """{"name":"Lifecycle scene","entities":{"light.kitchen_lights":"on"}}"""
        );

        await hass.SucceedsAsync(
            "scene",
            "update",
            scene,
            "--data",
            """{"name":"Lifecycle scene","entities":{"light.kitchen_lights":"off"}}"""
        );
        var got = await hass.SucceedsAsync("scene", "get", scene, "--json");
        var light = got.Json.GetProperty("entities").GetProperty("light.kitchen_lights");
        Assert.Equal("off", light.GetString());

        var activated = await hass.SucceedsAsync("scene", "activate", scene, "--json");
        Assert.Equal(scene, activated.Json.GetProperty("entity_id").GetString());

        var list = await hass.SucceedsAsync("scene", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith($"{scene}\tLifecycle scene\tconfig\t1\t", StringComparison.Ordinal)
        );

        var deleted = await hass.SucceedsAsync("scene", "delete", scene, "--porcelain");
        Assert.Equal(scene, deleted.Out.Trim());
    }

    private async Task<string?> SwitchAsync(string action)
    {
        var run = await hass.SucceedsAsync("automation", action, Automation, "--json");
        return run.Json.GetProperty("state").GetString();
    }

    /// <summary>
    /// The result of the newest trace. Home Assistant runs the automation after the event
    /// call returns, so the trace may take a moment to appear.
    /// </summary>
    private async Task<string?> LastTraceAsync()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var traces = (
                await hass.SucceedsAsync("automation", "trace", Automation, "--json")
            ).Json;
            if (traces.GetArrayLength() > 0)
                return traces[0].GetProperty("script_execution").GetString();
            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
        return null;
    }
}
