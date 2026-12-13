namespace Haus.HassClient;

public interface ISearchClient
{
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> RelatedAsync(
        string itemType,
        string itemId,
        CancellationToken cancellationToken = default
    );
}

internal sealed class SearchClient(IHassWebSocketClient ws) : ISearchClient
{
    public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> RelatedAsync(
        string itemType,
        string itemId,
        CancellationToken cancellationToken = default
    ) => ws.SearchRelatedAsync(itemType, itemId, cancellationToken);
}
