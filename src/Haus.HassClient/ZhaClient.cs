namespace Haus.HassClient;

public interface IZhaClient
{
    Task<IReadOnlyList<ZhaDevice>> ListDevicesAsync(CancellationToken cancellationToken = default);
    Task<ZhaDevice?> GetDeviceAsync(string ieee, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ZhaGroup>> ListGroupsAsync(CancellationToken cancellationToken = default);
    Task<ZhaGroup?> GetGroupAsync(int groupId, CancellationToken cancellationToken = default);
    Task<ZhaGroup> CreateGroupAsync(
        string name,
        IReadOnlyList<ZhaGroupMemberRef>? members = null,
        int? groupId = null,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<ZhaGroup>> DeleteGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    );
    Task<ZhaGroup> AddGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    );
    Task<ZhaGroup> RemoveGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    );
}

internal sealed class ZhaClient(IHassWebSocketClient ws) : IZhaClient
{
    public Task<IReadOnlyList<ZhaDevice>> ListDevicesAsync(
        CancellationToken cancellationToken = default
    ) => ws.ListZhaDevicesAsync(cancellationToken);

    public Task<ZhaDevice?> GetDeviceAsync(
        string ieee,
        CancellationToken cancellationToken = default
    ) => ws.GetZhaDeviceAsync(ieee, cancellationToken);

    public Task<IReadOnlyList<ZhaGroup>> ListGroupsAsync(
        CancellationToken cancellationToken = default
    ) => ws.ListZhaGroupsAsync(cancellationToken);

    public Task<ZhaGroup?> GetGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    ) => ws.GetZhaGroupAsync(groupId, cancellationToken);

    public Task<ZhaGroup> CreateGroupAsync(
        string name,
        IReadOnlyList<ZhaGroupMemberRef>? members = null,
        int? groupId = null,
        CancellationToken cancellationToken = default
    ) => ws.CreateZhaGroupAsync(name, members, groupId, cancellationToken);

    public Task<IReadOnlyList<ZhaGroup>> DeleteGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    ) => ws.DeleteZhaGroupAsync(groupId, cancellationToken);

    public Task<ZhaGroup> AddGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    ) => ws.AddZhaGroupMembersAsync(groupId, members, cancellationToken);

    public Task<ZhaGroup> RemoveGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    ) => ws.RemoveZhaGroupMembersAsync(groupId, members, cancellationToken);
}
