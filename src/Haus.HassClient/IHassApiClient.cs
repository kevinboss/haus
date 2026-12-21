using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Haus.HassClient;

public interface IHassApiClient
{
    // GET /api/
    Task<ApiStatus> GetApiStatusAsync(CancellationToken cancellationToken = default);

    // GET /api/states
    Task<IReadOnlyList<T>> ListStatesAsync<T>(CancellationToken cancellationToken = default);

    // GET /api/states/{entity_id}
    Task<T> GetStateAsync<T>(string entityId, CancellationToken cancellationToken = default);

    // POST /api/states/{entity_id}
    Task<T> SetStateAsync<T>(
        string entityId,
        object body,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/states/{entity_id}
    Task DeleteStateAsync(string entityId, CancellationToken cancellationToken = default);

    // GET /api/events
    Task<IReadOnlyList<EventType>> ListEventTypesAsync(
        CancellationToken cancellationToken = default
    );

    // POST /api/events/{event_type}
    Task<JsonElement> FireEventAsync(
        string eventType,
        object? data = null,
        CancellationToken cancellationToken = default
    );

    // GET /api/services
    Task<IReadOnlyList<ServiceDomain>> ListServiceDomainsAsync(
        CancellationToken cancellationToken = default
    );

    // POST /api/services/{domain}/{service}
    Task<JsonElement> CallServiceAsync(
        string domain,
        string service,
        object? data = null,
        CancellationToken cancellationToken = default
    );

    // POST /api/template
    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Home Assistant calls it a template. Nothing outside this repository references it."
    )]
    Task<string> RenderTemplateAsync(
        string template,
        object? variables = null,
        CancellationToken cancellationToken = default
    );

    // GET /api/config
    Task<CoreConfig> GetCoreConfigAsync(CancellationToken cancellationToken = default);

    // POST /api/config/core/check_config
    Task<ConfigCheckResult> CheckConfigAsync(CancellationToken cancellationToken = default);

    // GET /api/config/automation/config/{config_id}
    Task<T> GetAutomationConfigAsync<T>(
        string configId,
        CancellationToken cancellationToken = default
    );

    // POST /api/config/automation/config/{config_id}
    Task SaveAutomationConfigAsync(
        string configId,
        object config,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/automation/config/{config_id}
    Task DeleteAutomationConfigAsync(
        string configId,
        CancellationToken cancellationToken = default
    );

    // GET /api/config/script/config/{object_id}
    Task<T> GetScriptConfigAsync<T>(string objectId, CancellationToken cancellationToken = default);

    // POST /api/config/script/config/{object_id}
    Task SaveScriptConfigAsync(
        string objectId,
        object config,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/script/config/{object_id}
    Task DeleteScriptConfigAsync(string objectId, CancellationToken cancellationToken = default);

    // GET /api/config/scene/config/{config_id}
    Task<T> GetSceneConfigAsync<T>(string configId, CancellationToken cancellationToken = default);

    // POST /api/config/scene/config/{config_id}
    Task SaveSceneConfigAsync(
        string configId,
        object config,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/scene/config/{config_id}
    Task DeleteSceneConfigAsync(string configId, CancellationToken cancellationToken = default);

    // GET /api/history/period/{start}?filter_entity_id=...&end_time=...&minimal_response&no_attributes
    Task<IReadOnlyList<IReadOnlyList<HistoryState>>> GetHistoryAsync(
        DateTimeOffset startTime,
        IEnumerable<string> entityIds,
        DateTimeOffset? endTime = null,
        bool includeAttributes = true,
        CancellationToken cancellationToken = default
    );

    // GET /api/logbook/{start}?entity=...&end_time=...
    Task<IReadOnlyList<LogbookEntry>> ListLogbookEntriesAsync(
        DateTimeOffset startTime,
        string? entityId = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default
    );

    // POST /api/config/config_entries/options/flow {"handler": entry_id}
    Task<OptionsFlowStep> InitOptionsFlowAsync(
        string entryId,
        CancellationToken cancellationToken = default
    );

    // GET /api/config/config_entries/options/flow/{flow_id}
    Task<OptionsFlowStep> GetOptionsFlowAsync(
        string flowId,
        CancellationToken cancellationToken = default
    );

    // POST /api/config/config_entries/options/flow/{flow_id} body=user_input
    Task<OptionsFlowStep> ConfigureOptionsFlowAsync(
        string flowId,
        object userInput,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/config_entries/options/flow/{flow_id}
    Task AbortOptionsFlowAsync(string flowId, CancellationToken cancellationToken = default);

    // POST /api/config/config_entries/entry/{entry_id}/reload
    Task<ConfigEntryOperationResult> ReloadConfigEntryAsync(
        string entryId,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/config_entries/entry/{entry_id}
    Task<ConfigEntryOperationResult> RemoveConfigEntryAsync(
        string entryId,
        CancellationToken cancellationToken = default
    );

    // POST /api/config/config_entries/flow {"handler": domain, "entry_id": entry_id} — passing
    // entry_id makes HA start a reconfigure flow for that entry
    Task<OptionsFlowStep> StartConfigFlowAsync(
        string handler,
        string? entryId,
        CancellationToken cancellationToken = default
    );

    // GET /api/config/config_entries/flow/{flow_id} — current step of an in-progress flow
    Task<OptionsFlowStep> GetConfigFlowAsync(
        string flowId,
        CancellationToken cancellationToken = default
    );

    // POST /api/config/config_entries/flow/{flow_id} body=user_input
    Task<OptionsFlowStep> ConfigureConfigFlowAsync(
        string flowId,
        object userInput,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/config/config_entries/flow/{flow_id}
    Task AbortConfigFlowAsync(string flowId, CancellationToken cancellationToken = default);

    // GET /api/diagnostics/config_entry/{entry_id} — redacted diagnostics document
    Task<JsonElement> GetConfigEntryDiagnosticsAsync(
        string entryId,
        CancellationToken cancellationToken = default
    );

    // POST /api/repairs/issues/fix — start the fix flow for a repair issue
    Task<OptionsFlowStep> StartRepairFlowAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    );

    // GET /api/repairs/issues/fix/{flow_id}
    Task<OptionsFlowStep> GetRepairFlowAsync(
        string flowId,
        CancellationToken cancellationToken = default
    );

    // POST /api/repairs/issues/fix/{flow_id}
    Task<OptionsFlowStep> ConfigureRepairFlowAsync(
        string flowId,
        object userInput,
        CancellationToken cancellationToken = default
    );

    // DELETE /api/repairs/issues/fix/{flow_id}
    Task AbortRepairFlowAsync(string flowId, CancellationToken cancellationToken = default);
}
