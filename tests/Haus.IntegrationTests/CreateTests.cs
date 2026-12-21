namespace Haus.IntegrationTests;

public sealed class CreateTests(HassFixture hass)
{
    private const string Automation =
        """{"alias":"Load check","triggers":[{"trigger":"event","event_type":"load_check"}],"actions":[]}""";

    [Fact]
    public async Task Automation_create_names_the_entity_home_assistant_registered()
    {
        var run = await hass.HausAsync("automation", "create", "--json", "--data", Automation);

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        var entityId = run.Json.GetProperty("entity_id").GetString()!;
        Assert.StartsWith("automation.", entityId, StringComparison.Ordinal);
        await hass.HausAsync("automation", "delete", entityId);
    }

    [Fact]
    public async Task Automation_create_with_a_config_id_renames_the_entity_after_it()
    {
        var run = await hass.HausAsync(
            "automation",
            "create",
            "--porcelain",
            "--config-id",
            "load_check_b",
            "--data",
            Automation
        );

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        Assert.Equal("load_check_b\tautomation.load_check_b", run.Out.Trim());
        await hass.HausAsync("automation", "delete", "automation.load_check_b");
    }

    [Fact]
    public async Task Automation_get_summarizes_a_trigger_written_with_platform()
    {
        var created = await hass.HausAsync(
            "automation",
            "create",
            "--config-id",
            "platform_check",
            "--data",
            """{"alias":"Platform check","triggers":[{"platform":"state","entity_id":"sun.sun"}],"actions":[]}"""
        );
        Assert.True(created.ExitCode == ExitCodes.Success, created.ToString());

        var got = await hass.SucceedsAsync(
            "automation",
            "get",
            "automation.platform_check",
            "--porcelain"
        );

        Assert.Contains("trigger.1\tstate change: sun.sun", got.Lines);
        await hass.HausAsync("automation", "delete", "automation.platform_check");
    }

    [Fact]
    public async Task Script_create_names_the_script_entity()
    {
        var run = await hass.HausAsync(
            "script",
            "create",
            "--json",
            "--object-id",
            "load_check",
            "--data",
            """{"alias":"Load check","sequence":[]}"""
        );

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        Assert.Equal("script.load_check", run.Json.GetProperty("entity_id").GetString());
        await hass.HausAsync("script", "delete", "script.load_check");
    }

    [Fact]
    public async Task Script_create_refuses_an_object_id_in_use()
    {
        await hass.SucceedsAsync(
            "script",
            "create",
            "--object-id",
            "taken",
            "--data",
            """{"alias":"First","sequence":[]}"""
        );

        var run = await hass.HausAsync(
            "script",
            "create",
            "--json",
            "--object-id",
            "taken",
            "--data",
            """{"alias":"Second","sequence":[]}"""
        );

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Equal(
            "Object ID 'taken' is already in use. Pick a different --object-id.",
            run.JsonError
        );
        var kept = await hass.SucceedsAsync("script", "get", "script.taken", "--json");
        Assert.Equal("First", kept.Json.GetProperty("alias").GetString());
        await hass.HausAsync("script", "delete", "script.taken");
    }

    [Fact]
    public async Task Scene_create_names_the_entity_home_assistant_registered()
    {
        var run = await hass.HausAsync(
            "scene",
            "create",
            "--json",
            "--config-id",
            "load_check",
            "--data",
            """{"name":"Load check scene","entities":{"light.kitchen_lights":"on"}}"""
        );

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        Assert.Equal("scene.load_check_scene", run.Json.GetProperty("entity_id").GetString());
        await hass.HausAsync("scene", "delete", "scene.load_check_scene");
    }

    [Fact]
    public async Task Create_fails_when_home_assistant_does_not_load_the_saved_config()
    {
        await using (await hass.CommentOutAsync("script: !include scripts.yaml"))
        {
            await hass.HausAsync("hass", "reload", "script");

            var run = await hass.HausAsync(
                "script",
                "create",
                "--json",
                "--object-id",
                "never_loaded",
                "--data",
                """{"alias":"Never loaded","sequence":[]}"""
            );

            Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
            Assert.Equal(
                "Saved script never_loaded to scripts.yaml, but Home Assistant has not loaded it. "
                    + "Check that configuration.yaml has `script: !include scripts.yaml`, "
                    + "then run `haus hass reload script`.",
                run.JsonError
            );
        }

        await hass.HausAsync("hass", "reload", "script");
        await hass.HausAsync("script", "delete", "script.never_loaded");
    }
}
