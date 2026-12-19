using System.Diagnostics;
using System.Text.Json;
using Haus.HassClient;

namespace Haus.Commands.Hass;

public sealed record RestartOutcome(TimeSpan Elapsed, IReadOnlyList<ConfigEntry> FailedEntries);

internal sealed class RestartWaiter(IHassClient client)
{
    private const string RunningState = "RUNNING";
    private const string SetupInProgressState = "setup_in_progress";
    private const string IgnoredSource = "ignore";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    private static readonly HashSet<string> FailedStates =
    [
        "setup_error",
        "setup_retry",
        "migration_error",
        "not_loaded",
    ];

    private string _phase = "shut down";

    public async Task<RestartOutcome> WaitAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        var started = Stopwatch.GetTimestamp();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            // The old instance keeps answering for a moment after the restart request,
            // so RUNNING only counts once it has been seen going down.
            await PollUntilAsync(state => state != RunningState, deadline.Token);
            _phase = "start";
            await PollUntilAsync(state => state == RunningState, deadline.Token);
            _phase = "finish setting up integrations";
            var entries = await WaitForSetupAsync(deadline.Token);
            return new RestartOutcome(Stopwatch.GetElapsedTime(started), Failed(entries));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Home Assistant did not {_phase} within {timeout.TotalSeconds:F0}s. Run `haus status` to check on it."
            );
        }
    }

    private async Task PollUntilAsync(Func<string?, bool> done, CancellationToken cancellationToken)
    {
        while (!done(await GetCoreStateAsync(cancellationToken)))
            await Task.Delay(PollInterval, cancellationToken);
    }

    private async Task<string?> GetCoreStateAsync(CancellationToken cancellationToken)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        request.CancelAfter(RequestTimeout);
        try
        {
            return (await client.Config.GetAsync(request.Token)).State;
        }
        catch (Exception ex) when (IsUnavailable(ex, cancellationToken))
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<ConfigEntry>> WaitForSetupAsync(
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            var entries = await client.Integration.ListAsync(cancellationToken);
            if (entries.All(e => e.State != SetupInProgressState))
                return entries;
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static List<ConfigEntry> Failed(IEnumerable<ConfigEntry> entries) =>
        entries
            .Where(e =>
                e.DisabledBy is null
                && e.Source != IgnoredSource
                && e.State is not null
                && FailedStates.Contains(e.State)
            )
            .OrderBy(e => e.Domain, StringComparer.Ordinal)
            .ToList();

    private static bool IsUnavailable(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or InvalidOperationException or JsonException
        || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
