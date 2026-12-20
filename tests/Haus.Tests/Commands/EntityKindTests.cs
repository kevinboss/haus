using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class EntityKindTests
{
    [Theory]
    [InlineData("automation.morning", true)]
    [InlineData("light.bed_light", false)]
    [InlineData("morning", false)]
    public void An_automation_id_needs_the_automation_domain(string id, bool valid) =>
        Assert.Equal(valid, EntityKind.Automation.Validate(id).Successful);

    [Theory]
    [InlineData("script.notify", true)]
    [InlineData("notify", true)]
    [InlineData("light.bed_light", false)]
    public void A_script_id_may_leave_out_the_domain(string id, bool valid) =>
        Assert.Equal(valid, EntityKind.Script.ValidateOptionalDomain(id).Successful);

    [Fact]
    public void The_errors_name_the_id_and_the_list_command()
    {
        Assert.Equal(
            "light.bed_light is not an automation. Run `haus automation list` to see them.",
            EntityKind.Automation.Validate("light.bed_light").Message
        );
        Assert.Equal(
            "Scene not found: scene.nope. Run `haus scene list` to see them.",
            EntityKind.Scene.NotFound("scene.nope")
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
