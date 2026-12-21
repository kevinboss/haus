using System.Text.Json;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands;

/// <summary>
/// Waits out a flow step of type <c>progress</c>, such as a device login where the user enters
/// a code on another site. Home Assistant answers each read with the same progress step until
/// the task behind it ends, then with the next step.
/// </summary>
internal static class FlowProgress
{
    public const string ProgressType = "progress";

    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    // GitHub device codes, which integrations log in with through a progress step, expire after 15 minutes.
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Returns <paramref name="step"/> if it is not a progress step, or reads the flow again
    /// every <see cref="Interval"/> until Home Assistant returns another step type. Aborts the
    /// flow when <see cref="Limit"/> passes or the command is cancelled.
    /// </summary>
    public static async Task<OptionsFlowStep> WaitAsync(
        IOutputSettings settings,
        OptionsFlowStep step,
        Func<CancellationToken, Task<OptionsFlowStep>> read,
        Func<CancellationToken, Task> abort,
        CancellationToken cancellationToken,
        Func<TimeSpan, CancellationToken, Task>? delay = null
    )
    {
        if (step.Type != ProgressType)
            return step;

        delay ??= Task.Delay;
        WriteWaiting(settings, step);
        try
        {
            for (var waited = TimeSpan.Zero; waited < Limit; waited += Interval)
            {
                await delay(Interval, cancellationToken);
                step = await read(cancellationToken);
                if (step.Type != ProgressType)
                    return step;
            }
        }
        catch (OperationCanceledException)
        {
            await abort(CancellationToken.None);
            throw;
        }

        await abort(CancellationToken.None);
        throw new InvalidOperationException(
            $"Still waiting for {Action(step)} after {Limit.TotalMinutes:0} minutes. Nothing was saved."
        );
    }

    /// <summary>The line that says what the flow waits for, with the values the user needs.</summary>
    public static string Waiting(OptionsFlowStep step)
    {
        var values = step.DescriptionPlaceholders is { ValueKind: JsonValueKind.Object } p
            ? p.EnumerateObject().Select(v => $"{v.Name} {v.Value}").ToList()
            : [];
        return values.Count == 0
            ? $"Waiting for {Action(step)}."
            : $"Waiting for {Action(step)}: {string.Join(", ", values)}";
    }

    private static string Action(OptionsFlowStep step) =>
        step.ProgressAction ?? step.StepId ?? "the flow";

    private static void WriteWaiting(IOutputSettings settings, OptionsFlowStep step)
    {
        if (settings.Json || settings.Porcelain)
            Console.Error.WriteLine(Waiting(step));
        else
            AnsiConsole.MarkupLine($"[yellow]{Waiting(step).EscapeMarkup()}[/]");
    }
}
