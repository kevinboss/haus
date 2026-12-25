using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class ZhaJsonTests
{
    [Fact]
    public void Deserializes_zha_device_from_websocket_payload()
    {
        const string json = """
            {
              "ieee": "00:0d:6f:00:05:7d:2d:34",
              "nwk": 4660,
              "manufacturer": "Signify Netherlands B.V.",
              "model": "LWA017",
              "name": "Signify Netherlands B.V. LWA017",
              "user_given_name": "Ceiling Bulb 1",
              "area_id": "living_room",
              "device_reg_id": "abc123",
              "quirk_applied": false,
              "power_source": "Mains",
              "lqi": 255,
              "rssi": -45,
              "available": true,
              "device_type": "Router",
              "active_coordinator": false,
              "entities": [
                { "entity_id": "light.ceiling_bulb_1", "name": "Ceiling Bulb 1" }
              ]
            }
            """;

        var device = JsonSerializer.Deserialize<ZhaDevice>(json, HassJsonOptions.Default);

        Assert.NotNull(device);
        Assert.Equal("00:0d:6f:00:05:7d:2d:34", device.Ieee);
        Assert.Equal(4660, device.Nwk);
        Assert.Equal("Ceiling Bulb 1", device.DisplayName);
        Assert.Equal("Signify Netherlands B.V.", device.Manufacturer);
        Assert.Equal("LWA017", device.Model);
        Assert.Equal("Router", device.DeviceType);
        Assert.Equal(255, device.Lqi);
        Assert.True(device.Available);
        Assert.Single(device.Entities!);
        Assert.Equal("light.ceiling_bulb_1", device.Entities![0].EntityId);
    }

    [Fact]
    public void Deserializes_zha_group_from_websocket_payload()
    {
        const string json = """
            {
              "group_id": 2,
              "name": "Living Room Ceiling",
              "members": [
                {
                  "endpoint_id": 11,
                  "device": {
                    "ieee": "00:0d:6f:00:05:7d:2d:34",
                    "nwk": 4660,
                    "name": "Bulb 1",
                    "available": true
                  },
                  "entities": [
                    { "entity_id": "light.living_room_ceiling", "name": "Living Room Ceiling" }
                  ]
                }
              ]
            }
            """;

        var group = JsonSerializer.Deserialize<ZhaGroup>(json, HassJsonOptions.Default);

        Assert.NotNull(group);
        Assert.Equal(2, group.GroupId);
        Assert.Equal("Living Room Ceiling", group.Name);
        var member = Assert.Single(group.Members);
        Assert.Equal(11, member.EndpointId);
        Assert.Equal("00:0d:6f:00:05:7d:2d:34", member.Device.Ieee);
    }

    [Fact]
    public void Serializes_group_member_ref_in_snake_case()
    {
        var json = JsonSerializer.Serialize(
            new ZhaGroupMemberRef("00:0d:6f:00:05:7d:2d:34", 11),
            HassJsonOptions.Default
        );

        Assert.Equal("""{"ieee":"00:0d:6f:00:05:7d:2d:34","endpoint_id":11}""", json);
    }
}
