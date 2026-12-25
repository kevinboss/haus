using System.Text.Json;

namespace Haus.HassClient;

public interface IHassWebSocketClient
{
    // config/entity_registry/list
    Task<IReadOnlyList<EntityRegistryEntry>> ListEntityRegistryAsync(
        CancellationToken cancellationToken = default
    );

    // config/entity_registry/get
    Task<EntityRegistryEntry?> GetEntityRegistryEntryAsync(
        string entityId,
        CancellationToken cancellationToken = default
    );

    // config/entity_registry/update — null fields are not sent
    Task UpdateEntityRegistryEntryAsync(
        string entityId,
        EntityRegistryUpdate update,
        CancellationToken cancellationToken = default
    );

    // config/entity_registry/remove
    Task RemoveEntityRegistryEntryAsync(
        string entityId,
        CancellationToken cancellationToken = default
    );

    // config/area_registry/list
    Task<IReadOnlyList<AreaRegistryEntry>> ListAreaRegistryAsync(
        CancellationToken cancellationToken = default
    );

    // config/area_registry/create — returns the created area (area_id is server-assigned)
    Task<AreaRegistryEntry> CreateAreaAsync(
        NewArea area,
        CancellationToken cancellationToken = default
    );

    // config/area_registry/update — null fields are not sent; empty icon/floor clears
    Task UpdateAreaAsync(
        string areaId,
        AreaRegistryUpdate update,
        CancellationToken cancellationToken = default
    );

    // config/area_registry/delete
    Task DeleteAreaAsync(string areaId, CancellationToken cancellationToken = default);

    // config/label_registry/list
    Task<IReadOnlyList<LabelEntry>> ListLabelRegistryAsync(
        CancellationToken cancellationToken = default
    );

    // config/label_registry/create — returns the created label (label_id is server-assigned)
    Task<LabelEntry> CreateLabelAsync(
        NewLabel label,
        CancellationToken cancellationToken = default
    );

    // config/label_registry/update — null fields are not sent; empty color/icon/description clears
    Task UpdateLabelAsync(
        string labelId,
        LabelUpdate update,
        CancellationToken cancellationToken = default
    );

    // config/label_registry/delete
    Task DeleteLabelAsync(string labelId, CancellationToken cancellationToken = default);

    // config/device_registry/list
    Task<IReadOnlyList<DeviceRegistryEntry>> ListDeviceRegistryAsync(
        CancellationToken cancellationToken = default
    );

    // config/device_registry/update — null fields are not sent; empty area clears
    Task UpdateDeviceAsync(
        string deviceId,
        DeviceRegistryUpdate update,
        CancellationToken cancellationToken = default
    );

    // backup/info — core backup integration (works without Supervisor)
    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default);

    // backup/details {backup_id} — returns the `backup` object, null for an unknown ID
    Task<JsonElement?> GetBackupAsync(
        string backupId,
        CancellationToken cancellationToken = default
    );

    // backup/agents/info — storage agents a backup can be written to
    Task<IReadOnlyList<BackupAgent>> ListBackupAgentsAsync(
        CancellationToken cancellationToken = default
    );

    // backup/generate — starts a backup on the given agents (runs in the background)
    Task<BackupGenerateResult> GenerateBackupAsync(
        IReadOnlyList<string> agentIds,
        string? name,
        bool full,
        CancellationToken cancellationToken = default
    );

    // backup/delete {backup_id} — returns the error of each storage agent that failed
    Task<IReadOnlyDictionary<string, string>> DeleteBackupAsync(
        string backupId,
        CancellationToken cancellationToken = default
    );

    // lovelace/dashboards/list
    Task<IReadOnlyList<DashboardRegistryEntry>> ListDashboardsAsync(
        CancellationToken cancellationToken = default
    );

    // lovelace/dashboards/create
    Task<DashboardRegistryEntry> CreateDashboardAsync(
        NewDashboard dashboard,
        CancellationToken cancellationToken = default
    );

    // lovelace/dashboards/update — null fields are not sent
    Task UpdateDashboardAsync(
        string dashboardId,
        DashboardUpdate update,
        CancellationToken cancellationToken = default
    );

    // lovelace/dashboards/delete
    Task DeleteDashboardAsync(string dashboardId, CancellationToken cancellationToken = default);

    // lovelace/config (omit urlPath for the default dashboard)
    Task<JsonElement> GetDashboardConfigAsync(
        string? urlPath,
        CancellationToken cancellationToken = default
    );

    // lovelace/config/save
    Task SaveDashboardConfigAsync(
        string? urlPath,
        JsonElement config,
        CancellationToken cancellationToken = default
    );

    // trace/list
    Task<IReadOnlyList<TraceSummary>> ListTracesAsync(
        string domain,
        string itemId,
        CancellationToken cancellationToken = default
    );

    // trace/get — run details are deeply polymorphic; returned as JsonElement
    Task<JsonElement> GetTraceAsync(
        string domain,
        string itemId,
        string runId,
        CancellationToken cancellationToken = default
    );

    // system_log/list
    Task<IReadOnlyList<SystemLogEntry>> ListSystemLogAsync(
        CancellationToken cancellationToken = default
    );

    // recorder/statistics_during_period
    Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsRow>>> GetStatisticsDuringPeriodAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IEnumerable<string> statisticIds,
        string period,
        CancellationToken cancellationToken = default
    );

    // recorder/list_statistic_ids; statisticType is "mean" or "sum", null for all
    Task<IReadOnlyList<StatisticMetadata>> ListStatisticIdsAsync(
        string? statisticType,
        CancellationToken cancellationToken = default
    );

    // recorder/validate_statistics — statistic ID → issues
    Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsIssue>>> ValidateStatisticsAsync(
        CancellationToken cancellationToken = default
    );

    // recorder/clear_statistics
    Task ClearStatisticsAsync(
        IEnumerable<string> statisticIds,
        CancellationToken cancellationToken = default
    );

    // Marketplace commands. prefix is the domain they are registered under ("marketplace", or "hacs" for standalone HACS).
    // command is the rest of the type, e.g. "repositories/list".
    Task<JsonElement> SendMarketplaceCommandAsync(
        string prefix,
        string command,
        IReadOnlyDictionary<string, object?>? fields = null,
        CancellationToken cancellationToken = default
    );

    // {domain}/create — generic helper create (input_boolean, input_text, counter, timer, ...)
    Task<IReadOnlyList<JsonElement>> ListHelpersAsync(
        string domain,
        CancellationToken cancellationToken = default
    );

    Task<JsonElement> CreateHelperAsync(
        string domain,
        IReadOnlyDictionary<string, object?> fields,
        CancellationToken cancellationToken = default
    );

    Task<JsonElement> UpdateHelperAsync(
        string domain,
        string id,
        IReadOnlyDictionary<string, object?> fields,
        CancellationToken cancellationToken = default
    );

    // {domain}/delete — generic helper delete
    Task DeleteHelperAsync(string domain, string id, CancellationToken cancellationToken = default);

    Task<string> CreateZoneAsync(ZoneUpdate zone, CancellationToken cancellationToken = default);

    // zone/update — null fields are not sent
    Task UpdateZoneAsync(
        string zoneId,
        ZoneUpdate update,
        CancellationToken cancellationToken = default
    );

    Task DeleteZoneAsync(string zoneId, CancellationToken cancellationToken = default);

    // config/core/update — installation-level config (used for zone.home location)
    Task UpdateCoreConfigAsync(
        double? latitude = null,
        double? longitude = null,
        double? radius = null,
        CancellationToken cancellationToken = default
    );

    // config_entries/get
    Task<IReadOnlyList<ConfigEntry>> ListConfigEntriesAsync(
        CancellationToken cancellationToken = default
    );

    // config_entries/disable — disabled_by "user" to disable, null to re-enable
    Task<ConfigEntryOperationResult> SetConfigEntryDisabledAsync(
        string entryId,
        bool disabled,
        CancellationToken cancellationToken = default
    );

    // config_entries/flow/progress — flows HA started itself (reauth, discovery)
    Task<IReadOnlyList<ConfigFlowProgress>> ListFlowsInProgressAsync(
        CancellationToken cancellationToken = default
    );

    // repairs/list_issues
    Task<IReadOnlyList<RepairIssue>> ListRepairIssuesAsync(
        CancellationToken cancellationToken = default
    );

    // repairs/get_issue_data — the integration-supplied payload behind an issue
    Task<JsonElement> GetRepairIssueDataAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    );

    // repairs/ignore_issue — true to dismiss the issue, false to surface it again
    Task SetRepairIssueIgnoredAsync(
        string domain,
        string issueId,
        bool ignored,
        CancellationToken cancellationToken = default
    );

    // matter/commission — networkOnly false lets the Matter server onboard over Bluetooth
    Task CommissionMatterDeviceAsync(
        string code,
        bool networkOnly,
        CancellationToken cancellationToken = default
    );

    // zha/devices
    Task<IReadOnlyList<ZhaDevice>> ListZhaDevicesAsync(
        CancellationToken cancellationToken = default
    );

    // zha/device
    Task<ZhaDevice?> GetZhaDeviceAsync(string ieee, CancellationToken cancellationToken = default);

    // zha/groups
    Task<IReadOnlyList<ZhaGroup>> ListZhaGroupsAsync(CancellationToken cancellationToken = default);

    // zha/group
    Task<ZhaGroup?> GetZhaGroupAsync(int groupId, CancellationToken cancellationToken = default);

    // zha/group/add
    Task<ZhaGroup> CreateZhaGroupAsync(
        string name,
        IReadOnlyList<ZhaGroupMemberRef>? members = null,
        int? groupId = null,
        CancellationToken cancellationToken = default
    );

    // zha/group/remove
    Task<IReadOnlyList<ZhaGroup>> DeleteZhaGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    );

    // zha/group/members/add
    Task<ZhaGroup> AddZhaGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    );

    // zha/group/members/remove
    Task<ZhaGroup> RemoveZhaGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    );

    // search/related — item type → related item IDs, with types that have no matches left out
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> SearchRelatedAsync(
        string itemType,
        string itemId,
        CancellationToken cancellationToken = default
    );

    // supervisor/api —HA forwards the call to the Supervisor REST API and returns its `data`
    Task<JsonElement> CallSupervisorAsync(
        string endpoint,
        string method,
        object? data = null,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default
    );

    // frontend/get_translations — flat "component.<domain>.<category>.<key>.<field>" → text
    Task<IReadOnlyDictionary<string, string>> GetTranslationsAsync(
        string language,
        string category,
        IEnumerable<string> integrations,
        CancellationToken cancellationToken = default
    );
}
