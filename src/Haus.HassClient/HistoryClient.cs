namespace Haus.HassClient;

public interface IHistoryClient
{
    Task<IReadOnlyList<IReadOnlyList<HistoryState>>> GetAsync(
        DateTimeOffset startTime,
        IEnumerable<string> entityIds,
        DateTimeOffset? endTime = null,
        bool includeAttributes = true,
        CancellationToken cancellationToken = default
    );
}

internal sealed class HistoryClient(IHassApiClient api) : IHistoryClient
{
    public Task<IReadOnlyList<IReadOnlyList<HistoryState>>> GetAsync(
        DateTimeOffset startTime,
        IEnumerable<string> entityIds,
        DateTimeOffset? endTime = null,
        bool includeAttributes = true,
        CancellationToken cancellationToken = default
    ) => api.GetHistoryAsync(startTime, entityIds, endTime, includeAttributes, cancellationToken);
}
