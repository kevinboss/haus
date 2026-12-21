namespace Haus.IntegrationTests;

public sealed class LookupTests(HassFixture hass)
{
    private const string NotInRegistry = "Entity not found in the registry: light.nope.";

    [Theory]
    [InlineData("get")]
    [InlineData("delete")]
    public async Task Backup_commands_fail_on_an_unknown_backup(string command)
    {
        var run = await hass.HausAsync("backup", command, "no_such_backup");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "Backup not found: no_such_backup. Run `haus backup list` to see them.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("get")]
    [InlineData("reconfigure")]
    [InlineData("reload")]
    [InlineData("diagnostics")]
    [InlineData("enable")]
    [InlineData("disable")]
    [InlineData("remove")]
    [InlineData("configure")]
    [InlineData("reauth")]
    public async Task Integration_commands_fail_on_an_unknown_config_entry(string command)
    {
        var run = await hass.HausAsync("integration", command, "no_such_entry");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "Config entry not found: no_such_entry. Run `haus integration list` to see them.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("Entity not found: sensor.nope.", "state", "get", "sensor.nope")]
    [InlineData("Entity not found: sensor.nope.", "state", "delete", "sensor.nope")]
    [InlineData("Script not found: script.nope.", "script", "get", "script.nope")]
    [InlineData("Script not found: script.nope.", "script", "delete", "script.nope")]
    [InlineData(
        "Script not found: script.nope.",
        "script",
        "update",
        "script.nope",
        "--data",
        """{"alias":"Nope","sequence":[]}"""
    )]
    [InlineData(NotInRegistry, "entity", "get", "light.nope")]
    [InlineData(NotInRegistry, "entity", "update", "light.nope", "--name", "x")]
    [InlineData(NotInRegistry, "entity", "delete", "light.nope")]
    [InlineData(NotInRegistry, "entity", "rename", "light.nope", "x")]
    [InlineData(NotInRegistry, "entity", "rename-id", "light.nope", "light.nope_b")]
    [InlineData("Helper not found: input_boolean.nope.", "helper", "delete", "input_boolean.nope")]
    public async Task Commands_name_an_entity_home_assistant_does_not_know(
        string message,
        params string[] args
    )
    {
        var run = await hass.HausAsync(args);

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(message, run.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("automation", "get", "automation.yaml_only", "automations.yaml")]
    [InlineData("script", "get", "script.yaml_only_script", "scripts.yaml")]
    [InlineData("script", "delete", "script.yaml_only_script", "scripts.yaml")]
    public async Task Commands_refuse_a_config_kept_outside_the_include_file(
        string domain,
        string command,
        string id,
        string file
    )
    {
        var run = await hass.HausAsync(domain, command, id);

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains($"{id} is not stored in {file}", run.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Automation_commands_refuse_an_entity_of_another_domain()
    {
        var run = await hass.HausAsync("automation", "enable", "light.kitchen_lights");

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Contains(
            "light.kitchen_lights is not an automation. Run `haus automation list` to see them.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Automation_enable_fails_on_an_unknown_automation()
    {
        var run = await hass.HausAsync("automation", "enable", "automation.no_such_one");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "Automation not found: automation.no_such_one.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task App_commands_name_the_missing_supervisor()
    {
        var run = await hass.HausAsync("app", "list");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "This Home Assistant has no Supervisor. App commands need Home Assistant OS or a Supervised install.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Search_finds_what_an_automation_references()
    {
        var created = await hass.HausAsync(
            "automation",
            "create",
            "--config-id",
            "search_check",
            "--data",
            """{"alias":"Search check","triggers":[{"trigger":"event","event_type":"search_check"}],"actions":[{"action":"light.turn_on","target":{"entity_id":"light.kitchen_lights"}}]}"""
        );
        Assert.True(created.ExitCode == ExitCodes.Success, created.ToString());

        var run = await hass.HausAsync("search", "related", "automation.search_check", "--json");

        Assert.True(run.ExitCode == ExitCodes.Success, run.ToString());
        Assert.Contains("light.kitchen_lights", run.Out, StringComparison.Ordinal);
        await hass.HausAsync("automation", "delete", "automation.search_check");
    }
}
