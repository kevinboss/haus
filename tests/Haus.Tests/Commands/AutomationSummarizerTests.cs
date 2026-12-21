using System.Text.Json;
using Haus.Commands.Automation;

namespace Haus.Tests.Commands;

public sealed class AutomationSummarizerTests
{
    private static JsonElement Json(string json) => JsonElement.Parse(json);

    [Theory]
    [InlineData("""{"trigger":"time","at":"07:30:00"}""", "time at 07:30:00")]
    [InlineData(
        """{"trigger":"time","at":"07:30:00","weekday":["sat","sun"]}""",
        "time at 07:30:00 (sat, sun)"
    )]
    [InlineData(
        """{"trigger":"state","entity_id":"binary_sensor.door","to":"on"}""",
        "state change: binary_sensor.door → on"
    )]
    [InlineData(
        """{"trigger":"state","entity_id":["light.a","light.b"]}""",
        "state change: light.a, light.b"
    )]
    [InlineData(
        """{"trigger":"state","entity_id":"climate.hall","attribute":"hvac_action","to":"heating"}""",
        "state change: climate.hall [hvac_action = heating]"
    )]
    [InlineData(
        """{"trigger":"numeric_state","entity_id":"sensor.temp","above":25}""",
        "numeric state: sensor.temp"
    )]
    [InlineData("""{"trigger":"event","event_type":"zha_event"}""", "event: zha_event")]
    [InlineData("""{"trigger":"sun","event":"sunset"}""", "sun sunset")]
    [InlineData("""{"trigger":"webhook","webhook_id":"abc"}""", "webhook: abc")]
    [InlineData("""{"trigger":"mqtt","topic":"home/door"}""", "mqtt")]
    [InlineData("""{"platform":"state","entity_id":"sun.sun"}""", "state change: sun.sun")]
    [InlineData("""{"entity_id":"sun.sun"}""", "unknown")]
    public void Summarizes_triggers(string trigger, string expected)
    {
        Assert.Equal(expected, AutomationSummarizer.SummarizeTrigger(Json(trigger)));
    }

    [Theory]
    [InlineData("""{"condition":"state","entity_id":"light.a","state":"on"}""", "state: light.a")]
    [InlineData(
        """{"condition":"or","conditions":[{"condition":"state","entity_id":"light.a"},{"condition":"not","conditions":[{"condition":"sun"}]}]}""",
        "or(state: light.a, not(sun))"
    )]
    [InlineData("""{"condition":"and"}""", "and")]
    public void Summarizes_conditions(string condition, string expected)
    {
        Assert.Equal(expected, AutomationSummarizer.SummarizeCondition(Json(condition)));
    }

    [Theory]
    [InlineData(
        """{"action":"light.turn_on","target":{"entity_id":"light.hallway"}}""",
        "light.turn_on → light.hallway"
    )]
    [InlineData("""{"action":"notify.mobile_app","data":{"message":"hi"}}""", "notify.mobile_app")]
    [InlineData("""{"variables":{"room":"hall","level":3}}""", "variables: room, level")]
    [InlineData("""{"parallel":[{"delay":1}]}""", "parallel: 1 branch")]
    [InlineData("""{"choose":[{},{}]}""", "choose: 2 branches")]
    [InlineData(
        """{"if":[{"condition":"state","entity_id":"light.a"}],"then":[{"delay":1}],"else":[{"delay":1},{"delay":2}]}""",
        "if (state: light.a) → 1 then-step, 2 else-steps"
    )]
    [InlineData(
        """{"if":[{"condition":"template"}],"then":[{"delay":1},{"delay":2}]}""",
        "if (template) → 2 then-steps"
    )]
    [InlineData("""{"repeat":{"count":3,"sequence":[]}}""", "repeat × 3")]
    [InlineData("""{"repeat":{"until":[],"sequence":[]}}""", "repeat × until")]
    [InlineData("""{"delay":"00:05:00"}""", "delay: 00:05:00")]
    [InlineData("""{"stop":"Done"}""", "stop: Done")]
    [InlineData("""{"wait_for_trigger":[]}""", "unknown action")]
    public void Summarizes_actions(string action, string expected)
    {
        Assert.Equal(expected, AutomationSummarizer.SummarizeAction(Json(action)));
    }
}
