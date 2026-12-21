using System.Text.Json;
using Haus.Commands.Automation;
using Haus.Commands.Integration;
using Haus.Commands.Script;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class GetPorcelainTests
{
    [Fact]
    public void Automation_get_lists_its_settings_and_numbers_each_trigger_condition_and_action()
    {
        var config = JsonSerializer.Deserialize<AutomationConfig>(
            """
            {"alias":"Morning","mode":"restart",
             "triggers":[{"trigger":"event","event_type":"wake"}],
             "conditions":[{"condition":"state","entity_id":"sun.sun","state":"below_horizon"}],
             "actions":[{"delay":"00:00:01"},{"action":"light.turn_on","target":{"entity_id":"light.kitchen"}}]}
            """,
            HassJsonOptions.Default
        )!;
        var state = new AutomationState(
            "automation.morning",
            "on",
            new AutomationAttributes("morning_id", "Morning")
        );

        var rows = AutomationGetCommand.PorcelainRows("automation.morning", state, config);

        Assert.Equal(
            [
                ("entity_id", "automation.morning"),
                ("config_id", "morning_id"),
                ("alias", "Morning"),
                ("description", ""),
                ("state", "on"),
                ("mode", "restart"),
                ("trigger.1", AutomationSummarizer.SummarizeTrigger(config.Triggers[0])),
                ("condition.1", AutomationSummarizer.SummarizeCondition(config.Conditions![0])),
                ("action.1", "delay: 00:00:01"),
                ("action.2", AutomationSummarizer.SummarizeAction(config.Actions[1])),
            ],
            rows
        );
    }

    [Fact]
    public void Script_get_lists_its_fields_with_their_descriptions_and_numbers_each_action()
    {
        var config = JsonSerializer.Deserialize<ScriptConfig>(
            """
            {"alias":"Notify","description":"Sends a note",
             "fields":{"message":{"description":"What to send","required":true},"title":{}},
             "sequence":[{"action":"notify.notify","target":{"entity_id":"notify.phone"}}]}
            """,
            HassJsonOptions.Default
        )!;

        var rows = ScriptGetCommand.PorcelainRows("script.notify", config);

        Assert.Equal(
            [
                ("entity_id", "script.notify"),
                ("alias", "Notify"),
                ("description", "Sends a note"),
                ("mode", "single"),
                ("field.message", "What to send"),
                ("field.title", ""),
                ("action.1", "notify.notify → notify.phone"),
            ],
            rows
        );
    }

    [Fact]
    public void Diagnostics_lists_each_top_level_key_with_its_type_and_size()
    {
        var doc = JsonSerializer.Deserialize<JsonElement>(
            """{"home_assistant":{"a":1,"b":2},"issues":[],"version":"1.0"}"""
        );

        Assert.Equal(
            [
                ["home_assistant", "object", "2"],
                ["issues", "array", "0"],
                ["version", "string", ""],
            ],
            IntegrationDiagnosticsCommand.PorcelainRows(doc)
        );
    }
}
