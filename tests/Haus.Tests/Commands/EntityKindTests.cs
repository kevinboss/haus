using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class EntityKindTests
{
    [Theory]
    [InlineData("automation.morning", true)]
    [InlineData("light.bed_light", false)]
    [InlineData("morning", false)]
    public void An_automation_id_needs_the_automation_domain(string id, bool valid) =>
        Assert.Equal(valid, EntityKind.Automation.Validate(id) is null);

    [Theory]
    [InlineData("script.notify", true)]
    [InlineData("notify", true)]
    [InlineData("light.bed_light", false)]
    public void A_script_id_may_leave_out_the_domain(string id, bool valid) =>
        Assert.Equal(valid, EntityKind.Script.ValidateOptionalDomain(id) is null);

    [Fact]
    public void The_errors_name_the_id_and_the_list_command()
    {
        Assert.Equal(
            "light.bed_light is not an automation. Run `haus automation list` to see them.",
            EntityKind.Automation.Validate("light.bed_light")
        );
        Assert.Equal(
            "Scene not found: scene.nope. Run `haus scene list` to see them.",
            EntityKind.Scene.NotFound("scene.nope")
        );
    }

    [Theory]
    [InlineData("sun.sun", true)]
    [InlineData("nodot", false)]
    public void An_entity_id_needs_a_domain(string id, bool valid) =>
        Assert.Equal(valid, EntityKind.ValidateEntityId(id) is null);

    [Fact]
    public void Missing_entities_and_configs_say_what_is_missing()
    {
        Assert.Equal(
            "nodot is not an entity ID. Entity IDs look like light.kitchen.",
            EntityKind.ValidateEntityId("nodot")
        );
        Assert.Equal(
            "Entity not found: sensor.nope. Run `haus state list` to see them.",
            EntityKind.EntityNotFound("sensor.nope")
        );
        Assert.Equal(
            "Update not found: update.nope. Run `haus update list` to see them.",
            EntityKind.Update.NotFound("update.nope")
        );
        Assert.Equal(
            "script.notify is not stored in scripts.yaml, so haus can't read or change its config. "
                + "It is set up in YAML elsewhere or by an integration.",
            EntityKind.Script.NoConfig("script.notify")
        );
    }

    [Fact]
    public void A_config_that_never_loads_points_at_the_include_line() =>
        Assert.Equal(
            "Saved script notify to scripts.yaml, but Home Assistant has not loaded it. "
                + "Check that configuration.yaml has `script: !include scripts.yaml`, "
                + "then run `haus hass reload script`.",
            EntityKind.Script.NotLoaded("notify")
        );
}
