namespace Haus.HassClient;

public interface IStatisticsClient
{
    Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsRow>>> GetDuringPeriodAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IEnumerable<string> statisticIds,
        string period,
        CancellationToken cancellationToken = default
    );

    /// <summary>Lists the statistics the recorder keeps. <paramref name="statisticType"/> is "mean", "sum" or null for all.</summary>
    Task<IReadOnlyList<StatisticMetadata>> ListAsync(
        string? statisticType = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>The issues Developer tools → Statistics shows, by statistic ID.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsIssue>>> ValidateAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>Deletes the long-term statistics of these IDs for good.</summary>
    Task ClearAsync(
        IEnumerable<string> statisticIds,
        CancellationToken cancellationToken = default
    );
}

internal sealed class StatisticsClient(IHassWebSocketClient ws) : IStatisticsClient
{
    public Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsRow>>> GetDuringPeriodAsync(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        IEnumerable<string> statisticIds,
        string period,
        CancellationToken cancellationToken = default
    ) =>
        ws.GetStatisticsDuringPeriodAsync(
            startTime,
            endTime,
            statisticIds,
            period,
            cancellationToken
        );

    public Task<IReadOnlyList<StatisticMetadata>> ListAsync(
        string? statisticType = null,
        CancellationToken cancellationToken = default
    ) => ws.ListStatisticIdsAsync(statisticType, cancellationToken);

    public Task<IReadOnlyDictionary<string, IReadOnlyList<StatisticsIssue>>> ValidateAsync(
        CancellationToken cancellationToken = default
    ) => ws.ValidateStatisticsAsync(cancellationToken);

    public Task ClearAsync(
        IEnumerable<string> statisticIds,
        CancellationToken cancellationToken = default
    ) => ws.ClearStatisticsAsync(statisticIds, cancellationToken);
}
