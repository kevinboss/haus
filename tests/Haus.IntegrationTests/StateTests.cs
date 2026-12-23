using System.Globalization;

namespace Haus.IntegrationTests;

public sealed class StateTests(HassFixture hass)
{
    [Fact]
    public async Task State_goes_through_set_get_list_and_delete()
    {
        const string sensor = "sensor.lifecycle_value";

        var set = await hass.SucceedsAsync(
            "state",
            "set",
            sensor,
            "42",
            "--attributes",
            """{"unit_of_measurement":"W"}""",
            "--json"
        );
        Assert.Equal("42", set.Json.GetProperty("state").GetString());

        var got = await hass.SucceedsAsync("state", "get", sensor, "--porcelain");
        Assert.Contains("state\t42", got.Lines);
        Assert.Contains("unit_of_measurement\tW", got.Lines);
        var lastChanged = got.Lines.Single(l =>
            l.StartsWith("last_changed\t", StringComparison.Ordinal)
        );
        DateTimeOffset.ParseExact(lastChanged.Split('\t')[1], "o", CultureInfo.InvariantCulture);

        var list = await hass.SucceedsAsync("state", "list", "--porcelain");
        Assert.Contains(list.Lines, l => l.StartsWith($"{sensor}\t42\t", StringComparison.Ordinal));

        var deleted = await hass.SucceedsAsync("state", "delete", sensor, "--json");
        Assert.Equal("deleted", deleted.Json.GetProperty("action").GetString());
        Assert.Equal(sensor, deleted.Json.GetProperty("entity_id").GetString());

        var gone = await hass.HausAsync("state", "get", sensor);
        Assert.True(gone.ExitCode == ExitCodes.Failure, gone.ToString());
    }

    [Fact]
    public async Task Service_call_changes_the_state_of_its_entity()
    {
        const string flag = "input_boolean.lifecycle_service";
        await hass.SucceedsAsync(
            "helper",
            "create",
            "boolean",
            "--name",
            "Lifecycle service",
            "--object-id",
            "lifecycle_service"
        );

        var called = await hass.SucceedsAsync(
            "service",
            "call",
            "input_boolean.turn_on",
            "--entity",
            flag,
            "--json"
        );
        Assert.Equal("turn_on", called.Json.GetProperty("service").GetString());

        var state = await hass.SucceedsAsync("state", "get", flag, "--json");
        Assert.Equal("on", state.Json.GetProperty("state").GetString());

        await hass.SucceedsAsync("helper", "delete", flag);
    }

    [Fact]
    public async Task Event_fire_names_the_event_it_fired()
    {
        var fired = await hass.SucceedsAsync(
            "event",
            "fire",
            "lifecycle_event",
            "--data",
            """{"source":"test"}""",
            "--json"
        );
        Assert.Equal("lifecycle_event", fired.Json.GetProperty("event_type").GetString());

        var porcelain = await hass.SucceedsAsync("event", "fire", "lifecycle_event", "--porcelain");
        Assert.Equal("lifecycle_event", porcelain.Out.Trim());
    }
}
