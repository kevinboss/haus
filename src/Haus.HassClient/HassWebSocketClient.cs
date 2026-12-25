using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;

namespace Haus.HassClient;

public sealed class HassWebSocketClient(ITokenProvider tokens) : IHassWebSocketClient, IDisposable
{
    private ClientWebSocket? _ws;
    private int _messageId;

    public async Task<IReadOnlyList<EntityRegistryEntry>> ListEntityRegistryAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config/entity_registry/list" },
            cancellationToken
        );
        return result.Deserialize<List<EntityRegistryEntry>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<EntityRegistryEntry?> GetEntityRegistryEntryAsync(
        string entityId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config/entity_registry/get", ["entity_id"] = entityId },
            cancellationToken
        );

        // HA wraps the entry under `entity_entry` on some versions, returns it directly on others.
        var entry = result.TryGetProperty("entity_entry", out var e) ? e : result;
        if (entry.ValueKind != JsonValueKind.Object)
            return null;
        return entry.Deserialize<EntityRegistryEntry>(HassJsonOptions.Default);
    }

    public Task UpdateEntityRegistryEntryAsync(
        string entityId,
        EntityRegistryUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/entity_registry/update",
            ["entity_id"] = entityId,
        };
        if (update.Name is not null)
            payload["name"] = update.Name.Length == 0 ? null : update.Name;
        if (update.Icon is not null)
            payload["icon"] = update.Icon.Length == 0 ? null : update.Icon;
        if (update.AreaId is not null)
            payload["area_id"] = update.AreaId.Length == 0 ? null : update.AreaId;
        if (update.NewEntityId is not null)
            payload["new_entity_id"] = update.NewEntityId;
        if (update.Disabled is not null)
            payload["disabled_by"] = update.Disabled.Value ? "user" : null;
        if (update.Hidden is not null)
            payload["hidden_by"] = update.Hidden.Value ? "user" : null;
        if (update.Labels is not null)
            payload["labels"] = update.Labels;
        return SendAsync(payload, cancellationToken);
    }

    public Task RemoveEntityRegistryEntryAsync(
        string entityId,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new() { ["type"] = "config/entity_registry/remove", ["entity_id"] = entityId },
            cancellationToken
        );

    public async Task<IReadOnlyList<AreaRegistryEntry>> ListAreaRegistryAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config/area_registry/list" },
            cancellationToken
        );
        return result.Deserialize<List<AreaRegistryEntry>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<AreaRegistryEntry> CreateAreaAsync(
        NewArea area,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/area_registry/create",
            ["name"] = area.Name,
        };
        if (area.Icon is not null)
            payload["icon"] = area.Icon;
        if (area.FloorId is not null)
            payload["floor_id"] = area.FloorId;

        var result = await SendAsync(payload, cancellationToken);
        return result.Deserialize<AreaRegistryEntry>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException(
                "Empty response from config/area_registry/create."
            );
    }

    public Task UpdateAreaAsync(
        string areaId,
        AreaRegistryUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/area_registry/update",
            ["area_id"] = areaId,
        };
        if (update.Name is not null)
            payload["name"] = update.Name;
        if (update.Icon is not null)
            payload["icon"] = update.Icon.Length == 0 ? null : update.Icon;
        if (update.FloorId is not null)
            payload["floor_id"] = update.FloorId.Length == 0 ? null : update.FloorId;
        if (update.Labels is not null)
            payload["labels"] = update.Labels;
        return SendAsync(payload, cancellationToken);
    }

    public Task DeleteAreaAsync(string areaId, CancellationToken cancellationToken = default) =>
        SendAsync(
            new() { ["type"] = "config/area_registry/delete", ["area_id"] = areaId },
            cancellationToken
        );

    public async Task<IReadOnlyList<DeviceRegistryEntry>> ListDeviceRegistryAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config/device_registry/list" },
            cancellationToken
        );
        return result.Deserialize<List<DeviceRegistryEntry>>(HassJsonOptions.Default) ?? [];
    }

    public Task UpdateDeviceAsync(
        string deviceId,
        DeviceRegistryUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/device_registry/update",
            ["device_id"] = deviceId,
        };
        if (update.NameByUser is not null)
            payload["name_by_user"] = update.NameByUser.Length == 0 ? null : update.NameByUser;
        if (update.AreaId is not null)
            payload["area_id"] = update.AreaId.Length == 0 ? null : update.AreaId;
        if (update.Disabled is not null)
            payload["disabled_by"] = update.Disabled.Value ? "user" : null;
        if (update.Labels is not null)
            payload["labels"] = update.Labels;
        return SendAsync(payload, cancellationToken);
    }

    public async Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "backup/info" }, cancellationToken);
        return result.Deserialize<BackupInfoResult>(HassJsonOptions.Default)?.Backups ?? [];
    }

    public async Task<JsonElement?> GetBackupAsync(
        string backupId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "backup/details", ["backup_id"] = backupId },
            cancellationToken
        );
        return result.TryGetProperty("backup", out var b) && b.ValueKind == JsonValueKind.Object
            ? b.Clone()
            : null;
    }

    public async Task<IReadOnlyList<BackupAgent>> ListBackupAgentsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "backup/agents/info" }, cancellationToken);
        return result.Deserialize<BackupAgentsResult>(HassJsonOptions.Default)?.Agents ?? [];
    }

    public async Task<BackupGenerateResult> GenerateBackupAsync(
        IReadOnlyList<string> agentIds,
        string? name,
        bool full,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "backup/generate",
            ["agent_ids"] = agentIds,
            ["include_homeassistant"] = true,
            ["include_database"] = full,
            ["include_all_addons"] = full,
            ["include_folders"] = Array.Empty<string>(),
        };
        if (name is not null)
            payload["name"] = name;

        var result = await SendAsync(payload, cancellationToken);
        return result.Deserialize<BackupGenerateResult>(HassJsonOptions.Default)
            ?? new BackupGenerateResult(null);
    }

    public async Task<IReadOnlyDictionary<string, string>> DeleteBackupAsync(
        string backupId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "backup/delete", ["backup_id"] = backupId },
            cancellationToken
        );
        return
            result.TryGetProperty("agent_errors", out var errors)
            && errors.ValueKind == JsonValueKind.Object
            ? errors.EnumerateObject().ToDictionary(e => e.Name, e => e.Value.ToString())
            : new Dictionary<string, string>();
    }

    public async Task<IReadOnlyList<LabelEntry>> ListLabelRegistryAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config/label_registry/list" },
            cancellationToken
        );
        return result.Deserialize<List<LabelEntry>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<LabelEntry> CreateLabelAsync(
        NewLabel label,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/label_registry/create",
            ["name"] = label.Name,
        };
        if (label.Color is not null)
            payload["color"] = label.Color;
        if (label.Icon is not null)
            payload["icon"] = label.Icon;
        if (label.Description is not null)
            payload["description"] = label.Description;

        var result = await SendAsync(payload, cancellationToken);
        return result.Deserialize<LabelEntry>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException(
                "Empty response from config/label_registry/create."
            );
    }

    public Task UpdateLabelAsync(
        string labelId,
        LabelUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "config/label_registry/update",
            ["label_id"] = labelId,
        };
        if (update.Name is not null)
            payload["name"] = update.Name;
        if (update.Color is not null)
            payload["color"] = update.Color.Length == 0 ? null : update.Color;
        if (update.Icon is not null)
            payload["icon"] = update.Icon.Length == 0 ? null : update.Icon;
        if (update.Description is not null)
            payload["description"] = update.Description.Length == 0 ? null : update.Description;
        return SendAsync(payload, cancellationToken);
    }

    public Task DeleteLabelAsync(string labelId, CancellationToken cancellationToken = default) =>
        SendAsync(
            new() { ["type"] = "config/label_registry/delete", ["label_id"] = labelId },
            cancellationToken
        );

    public async Task<IReadOnlyList<DashboardRegistryEntry>> ListDashboardsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "lovelace/dashboards/list" },
            cancellationToken
        );
        return result.Deserialize<List<DashboardRegistryEntry>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<DashboardRegistryEntry> CreateDashboardAsync(
        NewDashboard dashboard,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "lovelace/dashboards/create",
            ["url_path"] = dashboard.UrlPath,
            ["title"] = dashboard.Title,
            ["mode"] = "storage",
            ["show_in_sidebar"] = dashboard.ShowInSidebar,
            ["require_admin"] = dashboard.RequireAdmin,
        };
        if (dashboard.Icon is not null)
            payload["icon"] = dashboard.Icon;

        var result = await SendAsync(payload, cancellationToken);
        return result.Deserialize<DashboardRegistryEntry>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException(
                "Empty response from lovelace/dashboards/create."
            );
    }

    public Task UpdateDashboardAsync(
        string dashboardId,
        DashboardUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "lovelace/dashboards/update",
            ["dashboard_id"] = dashboardId,
        };
        if (update.Title is not null)
            payload["title"] = update.Title;
        if (update.Icon is not null)
            payload["icon"] = update.Icon.Length == 0 ? null : update.Icon;
        if (update.ShowInSidebar is not null)
            payload["show_in_sidebar"] = update.ShowInSidebar.Value;
        if (update.RequireAdmin is not null)
            payload["require_admin"] = update.RequireAdmin.Value;
        return SendAsync(payload, cancellationToken);
    }

    public Task DeleteDashboardAsync(
        string dashboardId,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new() { ["type"] = "lovelace/dashboards/delete", ["dashboard_id"] = dashboardId },
            cancellationToken
        );

    public Task<JsonElement> GetDashboardConfigAsync(
        string? urlPath,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?> { ["type"] = "lovelace/config" };
        if (urlPath is not null)
            payload["url_path"] = urlPath;
        return SendAsync(payload, cancellationToken);
    }

    public Task SaveDashboardConfigAsync(
        string? urlPath,
        JsonElement config,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "lovelace/config/save",
            ["config"] = config,
        };
        if (urlPath is not null)
            payload["url_path"] = urlPath;
        return SendAsync(payload, cancellationToken);
    }

    public async Task<IReadOnlyList<TraceSummary>> ListTracesAsync(
        string domain,
        string itemId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "trace/list",
                ["domain"] = domain,
                ["item_id"] = itemId,
            },
            cancellationToken
        );
        return result.Deserialize<List<TraceSummary>>(HassJsonOptions.Default) ?? [];
    }

    public Task<JsonElement> GetTraceAsync(
        string domain,
        string itemId,
        string runId,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new()
            {
                ["type"] = "trace/get",
                ["domain"] = domain,
                ["item_id"] = itemId,
                ["run_id"] = runId,
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<SystemLogEntry>> ListSystemLogAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "system_log/list" }, cancellationToken);
        return result.ValueKind == JsonValueKind.Array
            ? result.EnumerateArray().Select(SystemLogEntry.From).ToList()
            : [];
    }

    public async Task<
        IReadOnlyDictionary<string, IReadOnlyList<StatisticsRow>>
    > GetStatisticsDuringPeriodAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IEnumerable<string> statisticIds,
        string period,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "recorder/statistics_during_period",
                ["start_time"] = startTime.ToString("o", CultureInfo.InvariantCulture),
                ["end_time"] = endTime.ToString("o", CultureInfo.InvariantCulture),
                ["statistic_ids"] = statisticIds.ToArray(),
                ["period"] = period,
            },
            cancellationToken
        );
        var byEntity = result.Deserialize<Dictionary<string, List<StatisticsRow>>>(
            HassJsonOptions.Default
        ) ?? [];
        return byEntity.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<StatisticsRow>)kv.Value);
    }

    public async Task<IReadOnlyList<StatisticMetadata>> ListStatisticIdsAsync(
        string? statisticType,
        CancellationToken cancellationToken = default
    )
    {
        var request = new Dictionary<string, object?> { ["type"] = "recorder/list_statistic_ids" };
        if (statisticType is not null)
            request["statistic_type"] = statisticType;
        var result = await SendAsync(request, cancellationToken);
        return result.Deserialize<List<StatisticMetadata>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<
        IReadOnlyDictionary<string, IReadOnlyList<StatisticsIssue>>
    > ValidateStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync(
            new() { ["type"] = "recorder/validate_statistics" },
            cancellationToken
        );
        var byId = result.Deserialize<Dictionary<string, List<StatisticsIssue>>>(
            HassJsonOptions.Default
        ) ?? [];
        return byId.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<StatisticsIssue>)kv.Value);
    }

    public Task ClearStatisticsAsync(
        IEnumerable<string> statisticIds,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new()
            {
                ["type"] = "recorder/clear_statistics",
                ["statistic_ids"] = statisticIds.ToArray(),
            },
            cancellationToken
        );

    public Task<JsonElement> SendMarketplaceCommandAsync(
        string prefix,
        string command,
        IReadOnlyDictionary<string, object?>? fields = null,
        CancellationToken cancellationToken = default
    )
    {
        var payload = fields is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(fields);
        payload["type"] = $"{prefix}/{command}";
        return SendAsync(payload, cancellationToken);
    }

    public async Task<IReadOnlyList<JsonElement>> ListHelpersAsync(
        string domain,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = $"{domain}/list" }, cancellationToken);
        return result.ValueKind == JsonValueKind.Array
            ? [.. result.EnumerateArray().Select(e => e.Clone())]
            : [];
    }

    public Task<JsonElement> CreateHelperAsync(
        string domain,
        IReadOnlyDictionary<string, object?> fields,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>(fields) { ["type"] = $"{domain}/create" };
        return SendAsync(payload, cancellationToken);
    }

    public Task<JsonElement> UpdateHelperAsync(
        string domain,
        string id,
        IReadOnlyDictionary<string, object?> fields,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>(fields)
        {
            ["type"] = $"{domain}/update",
            [$"{domain}_id"] = id,
        };
        return SendAsync(payload, cancellationToken);
    }

    public Task DeleteHelperAsync(
        string domain,
        string id,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new() { ["type"] = $"{domain}/delete", [$"{domain}_id"] = id },
            cancellationToken
        );

    public async Task<string> CreateZoneAsync(
        ZoneUpdate zone,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?> { ["type"] = "zone/create" };
        AddZoneFields(payload, zone);
        var result = await SendAsync(payload, cancellationToken);
        return result.GetProperty("id").GetString()!;
    }

    public Task UpdateZoneAsync(
        string zoneId,
        ZoneUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "zone/update",
            ["zone_id"] = zoneId,
        };
        AddZoneFields(payload, update);
        return SendAsync(payload, cancellationToken);
    }

    public Task DeleteZoneAsync(string zoneId, CancellationToken cancellationToken = default) =>
        SendAsync(new() { ["type"] = "zone/delete", ["zone_id"] = zoneId }, cancellationToken);

    private static void AddZoneFields(Dictionary<string, object?> payload, ZoneUpdate zone)
    {
        if (zone.Name is not null)
            payload["name"] = zone.Name;
        if (zone.Latitude is not null)
            payload["latitude"] = zone.Latitude.Value;
        if (zone.Longitude is not null)
            payload["longitude"] = zone.Longitude.Value;
        if (zone.Radius is not null)
            payload["radius"] = zone.Radius.Value;
        if (zone.Passive is not null)
            payload["passive"] = zone.Passive.Value;
        if (zone.Icon is not null)
            payload["icon"] = zone.Icon;
    }

    public Task UpdateCoreConfigAsync(
        double? latitude = null,
        double? longitude = null,
        double? radius = null,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?> { ["type"] = "config/core/update" };
        if (latitude is not null)
            payload["latitude"] = latitude.Value;
        if (longitude is not null)
            payload["longitude"] = longitude.Value;
        if (radius is not null)
            payload["radius"] = radius.Value;
        return SendAsync(payload, cancellationToken);
    }

    public async Task<IReadOnlyList<ConfigEntry>> ListConfigEntriesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "config_entries/get" }, cancellationToken);
        return result.Deserialize<List<ConfigEntry>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<ConfigEntryOperationResult> SetConfigEntryDisabledAsync(
        string entryId,
        bool disabled,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "config_entries/disable",
                ["entry_id"] = entryId,
                ["disabled_by"] = disabled ? "user" : null,
            },
            cancellationToken
        );
        return result.Deserialize<ConfigEntryOperationResult>(HassJsonOptions.Default)
            ?? new ConfigEntryOperationResult(false);
    }

    public async Task<IReadOnlyList<ConfigFlowProgress>> ListFlowsInProgressAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "config_entries/flow/progress" },
            cancellationToken
        );
        return result.Deserialize<List<ConfigFlowProgress>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<IReadOnlyList<RepairIssue>> ListRepairIssuesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "repairs/list_issues" }, cancellationToken);
        return result.TryGetProperty("issues", out var issues)
            ? issues.Deserialize<List<RepairIssue>>(HassJsonOptions.Default) ?? []
            : [];
    }

    public async Task<JsonElement> GetRepairIssueDataAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "repairs/get_issue_data",
                ["domain"] = domain,
                ["issue_id"] = issueId,
            },
            cancellationToken
        );
        return result.TryGetProperty("issue_data", out var data) ? data.Clone() : default;
    }

    public Task SetRepairIssueIgnoredAsync(
        string domain,
        string issueId,
        bool ignored,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new()
            {
                ["type"] = "repairs/ignore_issue",
                ["domain"] = domain,
                ["issue_id"] = issueId,
                ["ignore"] = ignored,
            },
            cancellationToken
        );

    public Task CommissionMatterDeviceAsync(
        string code,
        bool networkOnly,
        CancellationToken cancellationToken = default
    ) =>
        SendAsync(
            new()
            {
                ["type"] = "matter/commission",
                ["code"] = code,
                ["network_only"] = networkOnly,
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<ZhaDevice>> ListZhaDevicesAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "zha/devices" }, cancellationToken);
        return result.Deserialize<List<ZhaDevice>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<ZhaDevice?> GetZhaDeviceAsync(
        string ieee,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await SendAsync(
                new() { ["type"] = "zha/device", ["ieee"] = ieee },
                cancellationToken
            );
            return result.Deserialize<ZhaDevice>(HassJsonOptions.Default);
        }
        catch (HassWebSocketException ex) when (ex.Code == HassWebSocketException.NotFoundCode)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ZhaGroup>> ListZhaGroupsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(new() { ["type"] = "zha/groups" }, cancellationToken);
        return result.Deserialize<List<ZhaGroup>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<ZhaGroup?> GetZhaGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await SendAsync(
                new() { ["type"] = "zha/group", ["group_id"] = groupId },
                cancellationToken
            );
            return result.Deserialize<ZhaGroup>(HassJsonOptions.Default);
        }
        catch (HassWebSocketException ex) when (ex.Code == HassWebSocketException.NotFoundCode)
        {
            return null;
        }
    }

    public async Task<ZhaGroup> CreateZhaGroupAsync(
        string name,
        IReadOnlyList<ZhaGroupMemberRef>? members = null,
        int? groupId = null,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "zha/group/add",
            ["group_name"] = name,
        };
        if (groupId is not null)
            payload["group_id"] = groupId.Value;
        if (members is { Count: > 0 })
            payload["members"] = JsonSerializer.SerializeToElement(
                members,
                HassJsonOptions.Default
            );

        var result = await SendAsync(payload, cancellationToken);
        return result.Deserialize<ZhaGroup>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException("Home Assistant returned an empty ZHA group.");
    }

    public async Task<IReadOnlyList<ZhaGroup>> DeleteZhaGroupAsync(
        int groupId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new() { ["type"] = "zha/group/remove", ["group_ids"] = new[] { groupId } },
            cancellationToken
        );
        return result.Deserialize<List<ZhaGroup>>(HassJsonOptions.Default) ?? [];
    }

    public async Task<ZhaGroup> AddZhaGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "zha/group/members/add",
                ["group_id"] = groupId,
                ["members"] = JsonSerializer.SerializeToElement(members, HassJsonOptions.Default),
            },
            cancellationToken
        );
        return result.Deserialize<ZhaGroup>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException("Home Assistant returned an empty ZHA group.");
    }

    public async Task<ZhaGroup> RemoveZhaGroupMembersAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "zha/group/members/remove",
                ["group_id"] = groupId,
                ["members"] = JsonSerializer.SerializeToElement(members, HassJsonOptions.Default),
            },
            cancellationToken
        );
        return result.Deserialize<ZhaGroup>(HassJsonOptions.Default)
            ?? throw new InvalidOperationException("Home Assistant returned an empty ZHA group.");
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> SearchRelatedAsync(
        string itemType,
        string itemId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "search/related",
                ["item_type"] = itemType,
                ["item_id"] = itemId,
            },
            cancellationToken
        );

        return result.ValueKind == JsonValueKind.Object
            ? result
                .EnumerateObject()
                .ToDictionary(
                    p => p.Name,
                    p =>
                        (IReadOnlyList<string>)
                            p.Value.EnumerateArray().Select(v => v.GetString() ?? "").ToList()
                )
            : new Dictionary<string, IReadOnlyList<string>>();
    }

    public Task<JsonElement> CallSupervisorAsync(
        string endpoint,
        string method,
        object? data = null,
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default
    )
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "supervisor/api",
            ["endpoint"] = endpoint,
            ["method"] = method,
            ["timeout"] = timeoutSeconds,
        };
        if (data is not null)
            payload["data"] = data;
        return SendAsync(payload, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetTranslationsAsync(
        string language,
        string category,
        IEnumerable<string> integrations,
        CancellationToken cancellationToken = default
    )
    {
        var result = await SendAsync(
            new()
            {
                ["type"] = "frontend/get_translations",
                ["language"] = language,
                ["category"] = category,
                ["integration"] = integrations.ToArray(),
            },
            cancellationToken
        );

        return result.TryGetProperty("resources", out var resources)
            ? resources.Deserialize<Dictionary<string, string>>() ?? []
            : [];
    }

    private async Task<JsonElement> SendAsync(
        Dictionary<string, object?> command,
        CancellationToken cancellationToken
    )
    {
        var ws = await EnsureConnectedAsync(cancellationToken);
        var id = Interlocked.Increment(ref _messageId);
        command["id"] = id;

        await SendRawAsync(ws, command, cancellationToken);
        return await ReceiveResultAsync(ws, id, command["type"] as string, cancellationToken);
    }

    private async Task<ClientWebSocket> EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_ws is { State: WebSocketState.Open })
            return _ws;

        var (url, token) = await tokens.GetAccessTokenAsync(cancellationToken);
        var wsUrl =
            url.Replace("http://", "ws://").Replace("https://", "wss://") + "/api/websocket";

        _ws = new ClientWebSocket();
        await _ws.ConnectAsync(new Uri(wsUrl), cancellationToken);

        // auth_required
        await ReceiveAsync(_ws, cancellationToken);

        // authenticate
        await SendRawAsync(_ws, new { type = "auth", access_token = token }, cancellationToken);
        var authResp = await ReceiveAsync(_ws, cancellationToken);
        if (authResp.GetProperty("type").GetString() != "auth_ok")
            throw new InvalidOperationException("WebSocket authentication failed.");

        return _ws;
    }

    private static async Task SendRawAsync(
        ClientWebSocket ws,
        object data,
        CancellationToken cancellationToken
    )
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(data);
        await ws.SendAsync(json, WebSocketMessageType.Text, true, cancellationToken);
    }

    private static async Task<JsonElement> ReceiveAsync(
        ClientWebSocket ws,
        CancellationToken cancellationToken
    )
    {
        var buffer = new byte[65536];
        using var ms = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await ws.ReceiveAsync(buffer, cancellationToken);
            ms.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);

        ms.Position = 0;
        using var doc = await JsonDocument.ParseAsync(ms, cancellationToken: cancellationToken);
        return doc.RootElement.Clone();
    }

    private static async Task<JsonElement> ReceiveResultAsync(
        ClientWebSocket ws,
        int expectedId,
        string? type,
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            var msg = await ReceiveAsync(ws, cancellationToken);

            if (!msg.TryGetProperty("id", out var idProp) || idProp.GetInt32() != expectedId)
                continue;

            if (msg.TryGetProperty("success", out var success) && !success.GetBoolean())
                throw HassWebSocketException.FromError(
                    msg.TryGetProperty("error", out var err) ? err : null,
                    type
                );

            return msg.TryGetProperty("result", out var r) ? r.Clone() : default;
        }
    }

    public void Dispose() => _ws?.Dispose();
}
