namespace Haus.HassClient;

public sealed record ZhaDevice(
    string Ieee,
    int Nwk,
    string Name,
    string? Manufacturer = null,
    string? Model = null,
    string? UserGivenName = null,
    string? AreaId = null,
    string? DeviceRegId = null,
    string? DeviceType = null,
    string? PowerSource = null,
    int? Lqi = null,
    int? Rssi = null,
    DateTimeOffset? LastSeen = null,
    bool Available = false,
    bool QuirkApplied = false,
    string? QuirkClass = null,
    bool ActiveCoordinator = false,
    IReadOnlyList<ZhaDeviceEntity>? Entities = null
)
{
    public string DisplayName => UserGivenName ?? Name;
}

public sealed record ZhaDeviceEntity(string EntityId, string? Name = null);

public sealed record ZhaGroupMemberRef(string Ieee, int EndpointId);

public sealed record ZhaGroupMember(
    int EndpointId,
    ZhaDevice Device,
    IReadOnlyList<ZhaGroupMemberEntity>? Entities = null
);

public sealed record ZhaGroupMemberEntity(string EntityId, string? Name = null);

public sealed record ZhaGroup(int GroupId, string Name, IReadOnlyList<ZhaGroupMember> Members);
