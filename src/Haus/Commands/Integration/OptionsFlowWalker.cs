using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.HassClient;

namespace Haus.Commands.Integration;

/// <summary>
/// Input for an options flow: <see cref="FirstStep"/> from --data for whichever step comes
/// first, and <see cref="ByStep"/> from --step-data STEP=JSON by step ID.
/// </summary>
internal sealed record StepInputs(
    JsonObject? FirstStep,
    IReadOnlyDictionary<string, JsonObject> ByStep
)
{
    public static StepInputs Parse(string? firstStep, IEnumerable<string> stepData)
    {
        var byStep = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var item in stepData)
        {
            var (step, json) = Split(item);
            byStep[step] = JsonNode.Parse(json)!.AsObject();
        }
        return new StepInputs(
            firstStep is null ? null : JsonNode.Parse(firstStep)?.AsObject(),
            byStep
        );
    }

    /// <summary>
    /// The input by step ID once the flow's first step is known, with --data filed under it.
    /// </summary>
    public IReadOnlyDictionary<string, JsonObject> ByStepFrom(string? firstStepId)
    {
        if (FirstStep is null || firstStepId is null)
            return ByStep;
        if (ByStep.ContainsKey(firstStepId))
            throw new InvalidOperationException(
                $"Both --data and --step-data {firstStepId}= give input for the first step. Pass one of them."
            );
        return new Dictionary<string, JsonObject>(ByStep, StringComparer.Ordinal)
        {
            [firstStepId] = FirstStep,
        };
    }

    /// <summary>An error message for the first --step-data item that is not STEP=JSON object.</summary>
    public static string? Validate(IEnumerable<string> stepData)
    {
        foreach (var item in stepData)
        {
            var (step, json) = Split(item);
            if (step.Length == 0)
                return $"--step-data '{item}' must look like STEP_ID='{{...}}'.";
            try
            {
                if (JsonNode.Parse(json) is not JsonObject)
                    return $"--step-data for '{step}' must be a JSON object.";
            }
            catch (JsonException)
            {
                return $"--step-data for '{step}' is not valid JSON.";
            }
        }
        return null;
    }

    private static (string Step, string Json) Split(string item)
    {
        var separator = item.IndexOf('=', StringComparison.Ordinal);
        return separator < 0 ? ("", item) : (item[..separator], item[(separator + 1)..]);
    }
}

internal sealed record FlowWalk(
    OptionsFlowStep Step,
    IReadOnlyList<string> Steps,
    IReadOnlyList<string> UnusedSteps
);

/// <summary>
/// Carries an options flow through its forms and menus. Each form is submitted with the
/// caller's input for its step and the current values for every other field.
/// </summary>
internal sealed class OptionsFlowWalker(IIntegrationClient integration)
{
    private const int MaxSteps = 20;
    private const string FormType = "form";
    private const string MenuType = "menu";
    private const string NextStepKey = "next_step_id";

    /// <summary>
    /// Submits every step until the flow ends, which saves the options on success. A form that
    /// comes back for the same step was rejected, and is returned as it is.
    /// </summary>
    public Task<FlowWalk> SubmitAsync(
        string entryId,
        StepInputs inputs,
        CancellationToken cancellationToken
    ) => WalkAsync(entryId, inputs, _ => false, (_, _) => { }, cancellationToken);

    /// <summary>
    /// Walks to <paramref name="stepId"/> and returns that step without submitting it. Only
    /// forms Home Assistant marks as not the last step are submitted on the way, so the walk
    /// never saves the options.
    /// </summary>
    public Task<FlowWalk> WalkToAsync(
        string entryId,
        StepInputs inputs,
        string stepId,
        CancellationToken cancellationToken
    ) =>
        WalkAsync(
            entryId,
            inputs,
            step => step.StepId == stepId,
            (step, visited) => EnsureNotLastStep(step, stepId, visited),
            cancellationToken
        );

    /// <summary>Starts the flow, returns its first step, and closes the flow again.</summary>
    public async Task<OptionsFlowStep> FirstStepAsync(
        string entryId,
        CancellationToken cancellationToken
    )
    {
        var step = await integration.InitOptionsAsync(entryId, cancellationToken);
        if (step.Type is FormType or MenuType)
            await AbortAsync(step.FlowId);
        return step;
    }

    private async Task<FlowWalk> WalkAsync(
        string entryId,
        StepInputs inputs,
        Func<OptionsFlowStep, bool> isTarget,
        Action<OptionsFlowStep, IReadOnlyList<string>> beforeSubmit,
        CancellationToken cancellationToken
    )
    {
        var step = await integration.InitOptionsAsync(entryId, cancellationToken);
        var byStep = inputs.ByStepFrom(step.StepId);
        var visited = new List<string>();
        try
        {
            while (step.Type is FormType or MenuType && !isTarget(step))
            {
                var id = step.StepId ?? "";
                visited.Add(id);
                if (visited.Count > MaxSteps)
                    throw new InvalidOperationException(
                        $"The options flow did not end after {MaxSteps} steps."
                    );
                beforeSubmit(step, visited);

                var next = await SubmitStepAsync(
                    step,
                    byStep.GetValueOrDefault(id),
                    cancellationToken
                );
                var rejected = next.Type == FormType && next.StepId == id;
                step = next;
                if (rejected)
                    break;
            }

            if (isTarget(step))
                visited.Add(step.StepId ?? "");
            return new FlowWalk(step, visited, byStep.Keys.Except(visited).ToList());
        }
        finally
        {
            if (step.Type is FormType or MenuType)
                await AbortAsync(step.FlowId);
        }
    }

    private static void EnsureNotLastStep(
        OptionsFlowStep step,
        string target,
        IReadOnlyList<string> visited
    )
    {
        if (step.Type == FormType && step.LastStep != false)
            throw new InvalidOperationException(
                $"The flow went through {Path(visited)} without reaching '{target}'. "
                    + $"'{step.StepId}' is its last step, and submitting it would save the options."
            );
    }

    private Task<OptionsFlowStep> SubmitStepAsync(
        OptionsFlowStep step,
        JsonObject? input,
        CancellationToken cancellationToken
    ) =>
        integration.ConfigureOptionsAsync(
            step.FlowId,
            step.Type == MenuType ? MenuChoice(step, input) : FormValues(step, input),
            cancellationToken
        );

    private static JsonObject FormValues(OptionsFlowStep step, JsonObject? input)
    {
        var fields = FlowForm.Parse(step.DataSchema);
        var filled = FlowForm.Fill(fields, input);
        if (filled.UnknownFields.Count > 0)
            throw new InvalidOperationException(
                $"Step '{step.StepId}' has no field {string.Join(", ", filled.UnknownFields)}. "
                    + $"Its fields: {string.Join(", ", FlowForm.Flatten(fields).Select(f => f.Name))}."
            );
        return filled.Values;
    }

    private static JsonObject MenuChoice(OptionsFlowStep step, JsonObject? input)
    {
        if (input?[NextStepKey] is JsonValue choice && choice.TryGetValue<string>(out var next))
            return new JsonObject { [NextStepKey] = next };

        throw new InvalidOperationException(
            $"Step '{step.StepId}' is a menu. Pick an option with "
                + $"--step-data {step.StepId}='{{\"{NextStepKey}\": \"<option>\"}}'. "
                + $"Options: {string.Join(", ", MenuOptions(step))}."
        );
    }

    private static IEnumerable<string> MenuOptions(OptionsFlowStep step) =>
        step.MenuOptions switch
        {
            { ValueKind: JsonValueKind.Array } a => a.EnumerateArray()
                .Select(o => o.GetString() ?? ""),
            { ValueKind: JsonValueKind.Object } o => o.EnumerateObject().Select(p => p.Name),
            _ => [],
        };

    private async Task AbortAsync(string flowId)
    {
        try
        {
            await integration.AbortOptionsAsync(flowId, CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            // Home Assistant drops an abandoned flow on its own, so a failed abort leaves nothing behind.
        }
    }

    public static string Path(IEnumerable<string> steps) => string.Join(" → ", steps);
}
