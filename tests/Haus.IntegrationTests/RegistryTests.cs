using System.Text.Json;

namespace Haus.IntegrationTests;

public sealed class RegistryTests(HassFixture hass)
{
    private const string Light = "light.kitchen_lights";

    [Fact]
    public async Task Area_goes_through_create_get_update_list_and_delete()
    {
        var created = await hass.SucceedsAsync(
            "area",
            "create",
            "--json",
            "--name",
            "Lifecycle Room",
            "--icon",
            "mdi:sofa"
        );
        Assert.Equal("lifecycle_room", created.Json.GetProperty("area_id").GetString());

        await hass.SucceedsAsync("area", "update", "lifecycle_room", "--name", "Lifecycle Den");

        var got = await hass.SucceedsAsync("area", "get", "lifecycle_room", "--porcelain");
        Assert.Contains("name\tLifecycle Den", got.Lines);
        Assert.Contains("icon\tmdi:sofa", got.Lines);

        var list = await hass.SucceedsAsync("area", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith("lifecycle_room\tLifecycle Den\t", StringComparison.Ordinal)
        );

        var deleted = await hass.SucceedsAsync("area", "delete", "lifecycle_room", "--json");
        Assert.Equal("deleted", deleted.Json.GetProperty("action").GetString());

        var gone = await hass.HausAsync("area", "get", "lifecycle_room");
        Assert.True(gone.ExitCode == ExitCodes.Failure, gone.ToString());
    }

    [Fact]
    public async Task Label_goes_through_create_update_assign_remove_and_delete()
    {
        var created = await hass.SucceedsAsync(
            "label",
            "create",
            "--json",
            "--name",
            "Lifecycle Label",
            "--color",
            "red"
        );
        Assert.Equal("lifecycle_label", created.Json.GetProperty("label_id").GetString());

        await hass.SucceedsAsync(
            "label",
            "update",
            "lifecycle_label",
            "--description",
            "Set by a test"
        );
        var got = await hass.SucceedsAsync("label", "get", "lifecycle_label", "--porcelain");
        Assert.Contains("description\tSet by a test", got.Lines);

        var entity = (await hass.SucceedsAsync("entity", "get", Light, "--json")).Json;
        var deviceId = entity.GetProperty("device_id").GetString()!;

        var assigned = await hass.SucceedsAsync(
            "label",
            "assign",
            "lifecycle_label",
            "--entity",
            Light,
            "--device",
            deviceId,
            "--json"
        );
        Assert.Equal(2, assigned.Json.GetProperty("changed").GetInt32());
        Assert.Contains("lifecycle_label", await EntityLabelsAsync());
        Assert.Contains("lifecycle_label", await DeviceLabelsAsync(deviceId));

        await hass.SucceedsAsync(
            "label",
            "remove",
            "lifecycle_label",
            "--entity",
            Light,
            "--device",
            deviceId
        );
        Assert.DoesNotContain("lifecycle_label", await EntityLabelsAsync());
        Assert.DoesNotContain("lifecycle_label", await DeviceLabelsAsync(deviceId));

        var deleted = await hass.SucceedsAsync("label", "delete", "lifecycle_label", "--porcelain");
        Assert.Equal("lifecycle_label", deleted.Out.Trim());
    }

    [Fact]
    public async Task Zone_create_and_delete_lifecycle()
    {
        var created = await hass.SucceedsAsync(
            "zone",
            "create",
            "--name",
            "Lifecycle Office",
            "--lat",
            "47.3769",
            "--lng",
            "8.5417",
            "--radius",
            "200",
            "--passive",
            "--json"
        );
        var entityId = created.Json.GetProperty("entity_id").GetString()!;
        Assert.Equal("zone.lifecycle_office", entityId);

        var got = await hass.SucceedsAsync("zone", "get", entityId, "--json");
        Assert.Equal(200, got.Json.GetProperty("attributes").GetProperty("radius").GetDouble());
        Assert.True(got.Json.GetProperty("attributes").GetProperty("passive").GetBoolean());

        var deleted = await hass.SucceedsAsync("zone", "delete", entityId, "--porcelain");
        Assert.Equal(entityId, deleted.Out.Trim());
    }

    [Fact]
    public async Task Zone_update_changes_the_home_zone()
    {
        var updated = await hass.SucceedsAsync(
            "zone",
            "update",
            "zone.home",
            "--radius",
            "150",
            "--json"
        );
        Assert.Equal("updated", updated.Json.GetProperty("action").GetString());

        var got = await hass.SucceedsAsync("zone", "get", "zone.home", "--porcelain");
        Assert.Contains("radius\t150", got.Lines);

        await hass.SucceedsAsync("zone", "update", "zone.home", "--radius", "100");
    }

    [Fact]
    public async Task Entity_update_sets_name_area_and_visibility()
    {
        const string sensor = "sensor.outside_temperature";
        await hass.SucceedsAsync("area", "create", "--name", "Lifecycle Hall");

        await hass.SucceedsAsync(
            "entity",
            "update",
            sensor,
            "--name",
            "Lifecycle Outside",
            "--area",
            "lifecycle_hall"
        );
        await hass.SucceedsAsync("entity", "hide", sensor);
        var entity = (await hass.SucceedsAsync("entity", "get", sensor, "--json")).Json;
        Assert.Equal("Lifecycle Outside", entity.GetProperty("name").GetString());
        Assert.Equal("lifecycle_hall", entity.GetProperty("area_id").GetString());
        Assert.Equal("user", entity.GetProperty("hidden_by").GetString());

        await hass.SucceedsAsync("entity", "show", sensor);
        entity = (await hass.SucceedsAsync("entity", "get", sensor, "--json")).Json;
        Assert.Null(OptionalString(entity, "hidden_by"));

        var list = await hass.SucceedsAsync("entity", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith($"{sensor}\tLifecycle Outside\t", StringComparison.Ordinal)
        );

        const string renamed = "sensor.outside_temperature_b";
        await hass.SucceedsAsync(
            "entity",
            "update",
            sensor,
            "--new-id",
            renamed,
            "--name",
            "",
            "--area",
            ""
        );
        await hass.SucceedsAsync("entity", "disable", renamed);
        await hass.SucceedsAsync("entity", "hide", renamed);
        entity = (await hass.SucceedsAsync("entity", "get", renamed, "--json")).Json;
        Assert.Null(OptionalString(entity, "name"));
        Assert.Null(OptionalString(entity, "area_id"));
        Assert.Equal("user", entity.GetProperty("disabled_by").GetString());
        Assert.Equal("user", entity.GetProperty("hidden_by").GetString());

        await hass.SucceedsAsync("entity", "enable", renamed);
        await hass.SucceedsAsync("entity", "show", renamed);
        await hass.SucceedsAsync("entity", "update", renamed, "--new-id", sensor);
        await hass.SucceedsAsync("area", "delete", "lifecycle_hall");
    }

    [Fact]
    public async Task Device_update_sets_and_clears_the_area()
    {
        var entity = (await hass.SucceedsAsync("entity", "get", Light, "--json")).Json;
        var deviceId = entity.GetProperty("device_id").GetString()!;
        await hass.SucceedsAsync("area", "create", "--name", "Lifecycle Attic");

        var updated = await hass.SucceedsAsync(
            "device",
            "update",
            deviceId,
            "--area",
            "lifecycle_attic",
            "--json"
        );
        Assert.Equal(deviceId, updated.Json.GetProperty("id").GetString());
        Assert.Equal("lifecycle_attic", await DeviceAreaAsync(deviceId));

        await hass.SucceedsAsync("device", "disable", deviceId);
        var disabled = (await hass.SucceedsAsync("device", "get", deviceId, "--json")).Json;
        Assert.Equal("user", OptionalString(disabled, "disabled_by"));

        await hass.SucceedsAsync("device", "enable", deviceId);
        var enabled = (await hass.SucceedsAsync("device", "get", deviceId, "--json")).Json;
        Assert.Null(OptionalString(enabled, "disabled_by"));

        await hass.SucceedsAsync("device", "update", deviceId, "--area", "");
        Assert.Null(await DeviceAreaAsync(deviceId));

        var list = await hass.SucceedsAsync("device", "list", "--porcelain");
        Assert.Contains(list.Lines, l => l.StartsWith($"{deviceId}\t", StringComparison.Ordinal));

        await hass.SucceedsAsync("area", "delete", "lifecycle_attic");
    }

    private async Task<List<string?>> EntityLabelsAsync()
    {
        var entity = (await hass.SucceedsAsync("entity", "get", Light, "--json")).Json;
        return [.. entity.GetProperty("labels").EnumerateArray().Select(l => l.GetString())];
    }

    private async Task<List<string?>> DeviceLabelsAsync(string deviceId)
    {
        var device = (await hass.SucceedsAsync("device", "get", deviceId, "--json")).Json;
        return [.. device.GetProperty("labels").EnumerateArray().Select(l => l.GetString())];
    }

    private async Task<string?> DeviceAreaAsync(string deviceId)
    {
        var device = (await hass.SucceedsAsync("device", "get", deviceId, "--json")).Json;
        return OptionalString(device, "area_id");
    }

    private static string? OptionalString(JsonElement json, string property) =>
        json.TryGetProperty(property, out var value) ? value.GetString() : null;
}
