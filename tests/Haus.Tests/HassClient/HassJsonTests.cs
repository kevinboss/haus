using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class HassJsonTests
{
    private static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, HassJsonOptions.Default)!;

    private static string Write<T>(T value) =>
        JsonSerializer.Serialize(value, HassJsonOptions.Default);

    private const string RegistryEntryJson = """
        {
          "area_id": "kitchen",
          "categories": {},
          "config_entry_id": "01JABCDEF",
          "device_id": "4f1e",
          "disabled_by": null,
          "entity_category": null,
          "entity_id": "light.kitchen_ceiling",
          "has_entity_name": true,
          "hidden_by": null,
          "icon": null,
          "id": "9c1d",
          "labels": ["downstairs"],
          "name": null,
          "options": {"conversation": {"should_expose": true}},
          "original_name": "Ceiling",
          "platform": "hue",
          "translation_key": null,
          "unique_id": "00:17:88:01:0c:aa:bb:cc-0b"
        }
        """;

    [Fact]
    public void Entity_registry_entry_reads_a_registry_payload()
    {
        var entry = Read<EntityRegistryEntry>(RegistryEntryJson);

        Assert.Equal("light.kitchen_ceiling", entry.EntityId);
        Assert.Equal("hue", entry.Platform);
        Assert.Equal("kitchen", entry.AreaId);
        Assert.Equal(["downstairs"], entry.Labels);
        Assert.Equal("Ceiling", entry.DisplayName);
        Assert.Equal("active", entry.Status);
    }

    [Theory]
    [InlineData("\"user\"", "null", "disabled")]
    [InlineData("\"integration\"", "\"user\"", "disabled")]
    [InlineData("null", "\"integration\"", "hidden")]
    public void Entity_registry_status_prefers_disabled_over_hidden(
        string disabledBy,
        string hiddenBy,
        string expected
    )
    {
        var entry = Read<EntityRegistryEntry>(
            $$"""{"entity_id":"light.x","disabled_by":{{disabledBy}},"hidden_by":{{hiddenBy}}}"""
        );

        Assert.Equal(expected, entry.Status);
    }

    [Fact]
    public void Entity_registry_display_name_prefers_the_user_given_name_then_falls_back_to_the_id()
    {
        var named = Read<EntityRegistryEntry>(
            """{"entity_id":"light.x","name":"Mine","original_name":"Ceiling"}"""
        );
        var unnamed = Read<EntityRegistryEntry>("""{"entity_id":"light.x"}""");

        Assert.Equal("Mine", named.DisplayName);
        Assert.Equal("light.x", unnamed.DisplayName);
    }

    [Fact]
    public void Entity_registry_entry_does_not_write_its_computed_properties()
    {
        using var json = JsonDocument.Parse(Write(Read<EntityRegistryEntry>(RegistryEntryJson)));

        var names = json.RootElement.EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("entity_id", names);
        Assert.Contains("original_name", names);
        Assert.DoesNotContain("display_name", names);
        Assert.DoesNotContain("status", names);
        Assert.DoesNotContain("name", names);
    }

    [Fact]
    public void Update_records_write_snake_case_and_leave_out_unset_fields()
    {
        var json = Write(new EntityRegistryUpdate(NewEntityId: "light.new", Labels: ["a", "b"]));

        Assert.Equal("""{"new_entity_id":"light.new","labels":["a","b"]}""", json);
    }

    [Fact]
    public void Zone_update_reads_snake_case_input()
    {
        var update = Read<ZoneUpdate>(
            """{"name":"Work","latitude":47.05,"longitude":8.3,"radius":150,"passive":true}"""
        );

        Assert.Equal(new ZoneUpdate("Work", 47.05, 8.3, 150, true), update);
    }

    [Fact]
    public void Backup_info_takes_size_and_protection_from_its_agents()
    {
        var backup = Read<BackupInfo>(
            """
            {
              "backup_id": "abc123",
              "name": "Automatic backup 2026.12.1",
              "date": "2026-12-14T04:45:00.123456+01:00",
              "homeassistant_version": "2026.12.1",
              "homeassistant_included": true,
              "database_included": true,
              "with_automatic_settings": true,
              "failed_agent_ids": [],
              "agents": {
                "hassio.local": {"size": 1048576, "protected": false},
                "cloud.cloud": {"size": 2097152, "protected": true}
              }
            }
            """
        );

        Assert.Equal("abc123", backup.BackupId);
        Assert.True(backup.DatabaseIncluded);
        Assert.Equal(2097152, backup.SizeBytes);
        Assert.Equal(2.0, backup.SizeMb);
        Assert.True(backup.Protected);
        Assert.Equal(["hassio.local", "cloud.cloud"], backup.AgentIds);
    }

    [Fact]
    public void Backup_info_without_agents_has_no_size()
    {
        var backup = Read<BackupInfo>("""{"backup_id":"abc123","agents":{}}""");

        Assert.Null(backup.SizeBytes);
        Assert.Null(backup.SizeMb);
        Assert.False(backup.Protected);
        Assert.Empty(backup.AgentIds);
    }

    [Fact]
    public void Options_flow_step_reads_a_form_step()
    {
        var step = Read<OptionsFlowStep>(
            """
            {
              "type": "form",
              "flow_id": "01JFLOW",
              "handler": "hue",
              "step_id": "init",
              "data_schema": [{"name": "allow_unreachable", "type": "boolean", "default": false}],
              "errors": null,
              "description_placeholders": null,
              "last_step": true
            }
            """
        );

        Assert.Equal("form", step.Type);
        Assert.Equal("01JFLOW", step.FlowId);
        Assert.Equal("init", step.StepId);
        Assert.True(step.LastStep);
        Assert.Equal(1, step.DataSchema!.Value.GetArrayLength());
        Assert.Null(step.Url);
    }

    [Fact]
    public void Options_flow_step_reads_created_entry_id_from_config_flow_result()
    {
        var step = Read<OptionsFlowStep>(
            """
            {
              "type": "create_entry",
              "flow_id": "01JFLOW",
              "handler": "template",
              "title": "Battery (NiMH)",
              "result": {
                "entry_id": "01JENTRY",
                "domain": "template",
                "title": "Battery (NiMH)"
              }
            }
            """
        );

        Assert.Equal("01JENTRY", step.CreatedEntryId);
    }

    [Fact]
    public void Options_flow_step_allows_boolean_result_from_options_flow()
    {
        var step = Read<OptionsFlowStep>(
            """
            {
              "type": "create_entry",
              "flow_id": "01JFLOW",
              "result": true
            }
            """
        );

        Assert.Null(step.CreatedEntryId);
    }

    [Fact]
    public void Entity_registry_entry_reads_config_entry_id()
    {
        var entry = Read<EntityRegistryEntry>(
            """{"entity_id":"sensor.battery","config_entry_id":"01JENTRY"}"""
        );

        Assert.Equal("01JENTRY", entry.ConfigEntryId);
    }

    [Fact]
    public void System_log_entry_joins_the_message_parts()
    {
        using var json = JsonDocument.Parse(
            """
            {
              "name": "homeassistant.components.mqtt",
              "message": ["Unable to connect", "Retrying in 5s"],
              "level": "ERROR",
              "source": ["components/mqtt/client.py", 512],
              "timestamp": 1765800000.25,
              "exception": "Traceback (most recent call last): ...",
              "count": 3,
              "first_occurred": 1765790000.5
            }
            """
        );

        var entry = SystemLogEntry.From(json.RootElement);

        Assert.Equal(
            new SystemLogEntry(
                1765800000.25,
                "ERROR",
                "homeassistant.components.mqtt",
                "Unable to connect Retrying in 5s",
                "Traceback (most recent call last): ...",
                3
            ),
            entry
        );
    }

    [Fact]
    public void System_log_entry_counts_once_when_the_count_is_missing()
    {
        using var json = JsonDocument.Parse("""{"message":"boom","timestamp":1765800000}""");

        var entry = SystemLogEntry.From(json.RootElement);

        Assert.Equal(new SystemLogEntry(1765800000, "", "", "boom", null, 1), entry);
    }
}
