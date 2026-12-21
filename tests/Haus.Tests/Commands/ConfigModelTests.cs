using System.Text.Json;
using Haus.Commands;
using Haus.Commands.Automation;
using Haus.Commands.Helper;
using Haus.Commands.Scene;
using Haus.Commands.State;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class ConfigModelTests
{
    private static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, HassJsonOptions.Default)!;

    private const string AutomationJson = """
        {
          "id": "1765800000000",
          "alias": "Hallway light at night",
          "description": "",
          "mode": "restart",
          "max_exceeded": "silent",
          "triggers": [{"trigger": "state", "entity_id": "binary_sensor.hallway_motion", "to": "on"}],
          "conditions": [{"condition": "sun", "after": "sunset"}],
          "actions": [{"action": "light.turn_on", "target": {"entity_id": "light.hallway"}}]
        }
        """;

    [Fact]
    public void Automation_config_reads_an_automation_as_home_assistant_stores_it()
    {
        var config = Read<AutomationConfig>(AutomationJson);

        Assert.Equal("Hallway light at night", config.Alias);
        Assert.Equal(AutomationMode.Restart, config.Mode);
        Assert.Single(config.Triggers);
        Assert.Single(config.Conditions!);
        Assert.Single(config.Actions);
    }

    [Theory]
    [InlineData("""{"trigger":[]}""", "uses the old key trigger. Use triggers.")]
    [InlineData(
        """{"triggers":[],"condition":[]}""",
        "uses the old key condition. Use conditions."
    )]
    [InlineData("""{"triggers":[],"action":[]}""", "uses the old key action. Use actions.")]
    [InlineData("""{"triggers":[],"conditions":[],"actions":[]}""", null)]
    public void Automation_config_rejects_the_keys_from_before_2024_10(
        string json,
        string? expected
    ) => Assert.Equal(expected, AutomationConfig.RejectOldKeys(Read<JsonElement>(json)));

    [Fact]
    public void Automation_config_keeps_fields_it_does_not_model_when_written_back()
    {
        var json = JsonSerializer.Serialize(
            Read<AutomationConfig>(AutomationJson),
            HassJsonOptions.Default
        );

        using var written = JsonDocument.Parse(json);
        Assert.Equal("silent", written.RootElement.GetProperty("max_exceeded").GetString());
        Assert.Equal("restart", written.RootElement.GetProperty("mode").GetString());
        Assert.False(written.RootElement.TryGetProperty("additional_properties", out _));
    }

    [Fact]
    public void Automation_config_defaults_to_single_mode()
    {
        var config = Read<AutomationConfig>("""{"alias":"x","triggers":[],"actions":[]}""");

        Assert.Equal(AutomationMode.Single, config.Mode);
        Assert.Null(config.Conditions);
    }

    [Theory]
    [InlineData("""{"triggers":[],"actions":[]}""")]
    [InlineData("""{"alias":"x","actions":[]}""")]
    [InlineData("""{"alias":"x","triggers":[]}""")]
    [InlineData("""{"alias":"x","triggers":[],"actions":[],"mode":"sometimes"}""")]
    public void Automation_config_rejects_a_missing_required_field_or_unknown_mode(string json)
    {
        Assert.Throws<JsonException>(() => Read<AutomationConfig>(json));
    }

    [Fact]
    public void Scene_config_requires_entities()
    {
        var scene = Read<SceneConfig>(
            """{"name":"Movie","entities":{"light.tv":{"state":"on","brightness":40}}}"""
        );

        Assert.Equal(40, scene.Entities["light.tv"].GetProperty("brightness").GetInt32());
        Assert.Throws<JsonException>(() => Read<SceneConfig>("""{"name":"Movie"}"""));
    }

    [Fact]
    public void Entity_state_reads_a_state_from_the_rest_api()
    {
        var state = Read<EntityState>(
            """
            {
              "entity_id": "sensor.living_room_temperature",
              "state": "21.4",
              "attributes": {
                "state_class": "measurement",
                "unit_of_measurement": "°C",
                "device_class": "temperature",
                "friendly_name": "Living room temperature",
                "options": null
              },
              "last_changed": "2026-12-15T08:12:44.123456+00:00",
              "last_reported": "2026-12-15T08:12:44.123456+00:00",
              "last_updated": "2026-12-15T08:12:44.123456+00:00",
              "context": {"id": "01JF0000000000000000000000", "parent_id": null, "user_id": null}
            }
            """
        );

        Assert.Equal("sensor.living_room_temperature", state.EntityId);
        Assert.Equal("21.4", state.State);
        Assert.Equal("°C", state.Attributes["unit_of_measurement"]?.ToString());
        Assert.Null(state.Attributes["options"]);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 15, 8, 12, 44, TimeSpan.Zero).AddTicks(1234560),
            state.LastChanged
        );
    }

    [Theory]
    [InlineData("create_entry", null, true)]
    [InlineData("abort", "reauth_successful", true)]
    [InlineData("abort", "reconfigure_successful", true)]
    [InlineData("abort", "already_configured", false)]
    [InlineData("abort", null, false)]
    [InlineData("form", null, false)]
    public void Config_flow_succeeds_on_create_entry_or_a_successful_abort(
        string type,
        string? reason,
        bool expected
    )
    {
        var step = Step(
            new
            {
                type,
                flow_id = "f1",
                reason,
            }
        );

        Assert.Equal(expected, ConfigFlow.IsSuccess(step));
    }

    [Fact]
    public void Config_flow_form_without_fields_is_a_confirmation()
    {
        var empty = Step(
            new
            {
                type = "form",
                flow_id = "f1",
                data_schema = Array.Empty<object>(),
            }
        );
        var noSchema = Step(new { type = "form", flow_id = "f1" });
        var withField = Step(
            new
            {
                type = "form",
                flow_id = "f1",
                data_schema = new[] { new { name = "host", type = "string" } },
            }
        );
        var abort = Step(new { type = "abort", flow_id = "f1" });

        Assert.True(ConfigFlow.IsConfirmation(empty));
        Assert.True(ConfigFlow.IsConfirmation(noSchema));
        Assert.False(ConfigFlow.IsConfirmation(withField));
        Assert.False(ConfigFlow.IsConfirmation(abort));
    }

    [Fact]
    public void Every_helper_kind_maps_to_a_domain_and_back()
    {
        foreach (var kind in Enum.GetValues<HelperKind>())
            Assert.Equal(kind, HelperKinds.FromDomain(kind.Domain()));

        Assert.Null(HelperKinds.FromDomain("light"));
    }

    private static OptionsFlowStep Step(object payload) =>
        Read<OptionsFlowStep>(JsonSerializer.Serialize(payload));
}
