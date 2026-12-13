namespace Haus.HassClient;

public interface ILogbookClient
{
    Task<IReadOnlyList<LogbookEntry>> ListAsync(
        DateTimeOffset startTime,
        string? entityId = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default
    );
}

internal sealed class LogbookClient(IHassApiClient api) : ILogbookClient
{
    public Task<IReadOnlyList<LogbookEntry>> ListAsync(
        DateTimeOffset startTime,
        string? entityId = null,
        DateTimeOffset? endTime = null,
        CancellationToken cancellationToken = default
    ) => api.ListLogbookEntriesAsync(startTime, entityId, endTime, cancellationToken);
}
