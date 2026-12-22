using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.HassClient;
using Haus.Output;

namespace Haus.Commands.Integration;

/// <summary>
/// Input for an options flow: <see cref="FirstStep"/> from --data for whichever step comes
/// first, and <see cref="ByStep"/> from --step-data STEP=JSON by step ID, in the order given.
/// </summary>
internal sealed record StepInputs(
    JsonObject? FirstStep,
    IReadOnlyDictionary<string, IReadOnlyList<JsonObject>> ByStep
)
{
    public static StepInputs Parse(string? firstStep, IEnumerable<string> stepData)
    {
        var byStep = new Dictionary<string, List<JsonObject>>(StringComparer.Ordinal);
        foreach (var item in stepData)
        {
            var (step, json) = Split(item);
            if (!byStep.TryGetValue(step, out var inputs))
                byStep[step] = inputs = [];
            inputs.Add(JsonNode.Parse(json)!.AsObject());
        }
        return new StepInputs(
            firstStep is null ? null : JsonNode.Parse(firstStep)?.AsObject(),
            byStep.ToDictionary(
                p => p.Key,
                IReadOnlyList<JsonObject> (p) => p.Value,
                StringComparer.Ordinal
            )
        );
    }

    /// <summary>
    /// The input to hand out visit by visit once the flow's first step is known, with --data
    /// filed under it.
    /// </summary>
    public StepQueue QueueFrom(string? firstStepId)
    {
        if (FirstStep is null || firstStepId is null)
            return new StepQueue(ByStep);
        if (ByStep.ContainsKey(firstStepId))
            throw new InvalidOperationException(
                $"Both --data and --step-data {firstStepId}= give input for the first step. Pass one of them."
            );
        return new StepQueue(
            new Dictionary<string, IReadOnlyList<JsonObject>>(ByStep, StringComparer.Ordinal)
            {
                [firstStepId] = [FirstStep],
            }
        );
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
                    return JsonInput.NotAnObject($"--step-data for '{step}'");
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

/// <summary>
/// Hands out the input for each visit to a step, in the order it was given. A step without
/// input gets an empty object, so every field keeps its current value.
/// </summary>
internal sealed class StepQueue(IReadOnlyDictionary<string, IReadOnlyList<JsonObject>> byStep)
{
    private readonly Dictionary<string, Queue<JsonObject>> _left = byStep.ToDictionary(
        p => p.Key,
        p => new Queue<JsonObject>(p.Value),
        StringComparer.Ordinal
    );
    private readonly Dictionary<string, int> _visits = new(StringComparer.Ordinal);

    public JsonObject Next(string stepId)
    {
        var visit = _visits[stepId] = _visits.GetValueOrDefault(stepId) + 1;
        if (!_left.TryGetValue(stepId, out var left))
            return [];
        if (left.TryDequeue(out var input))
            return input;

        var given = byStep[stepId].Count;
        throw new InvalidOperationException(
            $"The flow reached step '{stepId}' for visit {visit}, but it was given "
                + $"{(given == 1 ? "only one input" : $"only {given} inputs")}. Nothing was saved. "
                + $"Pass --step-data {stepId}='{{...}}' once for each visit, in order."
        );
    }

    /// <summary>How many inputs each step had left when the flow ended, for the steps with any.</summary>
    public IReadOnlyList<UnusedInput> Unused() =>
        _left
            .Where(p => p.Value.Count > 0)
            .Select(p => new UnusedInput(p.Key, p.Value.Count))
            .ToList();
}

internal sealed record UnusedInput(string Step, int Count);

internal sealed record FlowWalk(
    OptionsFlowStep Step,
    IReadOnlyList<string> Steps,
    IReadOnlyList<UnusedInput> Unused
);

internal sealed record FlowTransport(
    Func<string, CancellationToken, Task<OptionsFlowStep>> Init,
    Func<string, CancellationToken, Task<OptionsFlowStep>> Get,
    Func<string, object, CancellationToken, Task<OptionsFlowStep>> Submit,
    Func<string, CancellationToken, Task> Abort
)
{
    public static FlowTransport Options(IIntegrationClient integration) =>
        new(
            integration.InitOptionsAsync,
            integration.GetOptionsAsync,
            integration.ConfigureOptionsAsync,
            integration.AbortOptionsAsync
        );

    public static FlowTransport Config(IIntegrationClient integration) =>
        new(
            integration.StartFlowAsync,
            integration.GetFlowAsync,
            integration.SubmitFlowAsync,
            integration.AbortFlowAsync
        );
}

/// <summary>
/// Carries a data-entry flow (options or config) through its forms and menus. Each form is
/// submitted with the input for its step and the current values for every other field.
/// </summary>
internal sealed class FlowWalker(FlowTransport transport, IOutputSettings settings)
{
    private const int MaxSteps = 20;
    private const string FormType = "form";
    private const string MenuType = "menu";
    private const string ExternalStepType = "external_step";
    private const string NextStepKey = "next_step_id";

    public static FlowWalker ForOptions(IIntegrationClient integration, IOutputSettings settings) =>
        new(FlowTransport.Options(integration), settings);

    public static FlowWalker ForConfig(IIntegrationClient integration, IOutputSettings settings) =>
        new(FlowTransport.Config(integration), settings);

    /// <summary>
    /// Submits every step until the flow ends. A form that comes back for the same step was
    /// rejected, and is returned as it is.
    /// </summary>
    public async Task<FlowWalk> SubmitAsync(
        string target,
        StepInputs inputs,
        CancellationToken cancellationToken
    )
    {
        var step = await StartAsync(target, cancellationToken);
        var queue = inputs.QueueFrom(step.StepId);
        string? submitted = null;
        var walk = await WalkAsync(
            step,
            (current, _) =>
            {
                if (current.Type == FormType && current.StepId == submitted)
                    return Task.FromResult<JsonObject?>(null);
                submitted = current.StepId;
                return Task.FromResult<JsonObject?>(queue.Next(current.StepId ?? ""));
            },
            cancellationToken
        );
        return walk with { Unused = queue.Unused() };
    }

    /// <summary>
    /// Submits every step with the input <paramref name="ask"/> returns for it, until the flow
    /// ends. A rejected form comes back to <paramref name="ask"/> with its errors.
    /// </summary>
    public async Task<FlowWalk> AskAsync(
        string target,
        Func<OptionsFlowStep, CancellationToken, Task<JsonObject>> ask,
        CancellationToken cancellationToken
    )
    {
        var step = await StartAsync(target, cancellationToken);
        return await WalkAsync(
            step,
            async (current, ct) => await ask(current, ct),
            cancellationToken
        );
    }

    /// <summary>Starts the flow, returns its first step, and closes the flow again.</summary>
    public async Task<OptionsFlowStep> FirstStepAsync(
        string target,
        CancellationToken cancellationToken
    )
    {
        var step = await StartAsync(target, cancellationToken);
        if (IsOpen(step) || step.Type == ExternalStepType)
            await AbortAsync(step.FlowId);
        return step;
    }

    /// <summary>Starts the flow and leaves it open, to be continued with <see cref="ContinueAsync"/>.</summary>
    public async Task<OptionsFlowStep> StartAsync(
        string target,
        CancellationToken cancellationToken
    )
    {
        var step = await transport.Init(target, cancellationToken);
        return await FlowProgress.WaitAsync(
            settings,
            step,
            ct => transport.Get(step.FlowId, ct),
            ct => transport.Abort(step.FlowId, ct),
            cancellationToken
        );
    }

    /// <summary>The step an open flow is waiting at.</summary>
    public Task<OptionsFlowStep> CurrentStepAsync(
        string flowId,
        CancellationToken cancellationToken
    ) => transport.Get(flowId, cancellationToken);

    /// <summary>
    /// Submits <paramref name="input"/> to the step an open flow is waiting at and returns the
    /// next one. The flow stays open unless that step ends it.
    /// </summary>
    public Task<OptionsFlowStep> ContinueAsync(
        OptionsFlowStep step,
        JsonObject input,
        CancellationToken cancellationToken
    ) => SubmitStepAsync(step, input, cancellationToken);

    public static bool IsOpen(OptionsFlowStep step) => step.Type is FormType or MenuType;

    private async Task<FlowWalk> WalkAsync(
        OptionsFlowStep step,
        Func<OptionsFlowStep, CancellationToken, Task<JsonObject?>> inputFor,
        CancellationToken cancellationToken
    )
    {
        var visited = new List<string>();
        try
        {
            while (IsOpen(step) && await inputFor(step, cancellationToken) is { } input)
            {
                var id = step.StepId ?? "";
                if (visited.LastOrDefault() != id)
                    visited.Add(id);
                if (visited.Count > MaxSteps)
                    throw new InvalidOperationException(
                        $"The flow did not end after {MaxSteps} steps."
                    );
                step = await SubmitStepAsync(step, input, cancellationToken);
            }
            return new FlowWalk(step, visited, []);
        }
        finally
        {
            if (IsOpen(step))
                await AbortAsync(step.FlowId);
        }
    }

    // Home Assistant answers input that fails the step's schema with HTTP 400 and
    // {"errors": {...}} instead of the form, and keeps the flow at that step.
    private async Task<OptionsFlowStep> SubmitStepAsync(
        OptionsFlowStep step,
        JsonObject input,
        CancellationToken cancellationToken
    )
    {
        var values = step.Type == MenuType ? MenuChoice(step, input) : FormValues(step, input);
        try
        {
            var next = await transport.Submit(step.FlowId, values, cancellationToken);
            return await FlowProgress.WaitAsync(
                settings,
                next,
                ct => transport.Get(step.FlowId, ct),
                ct => transport.Abort(step.FlowId, ct),
                cancellationToken
            );
        }
        catch (HassApiException ex)
            when (ex.StatusCode == HttpStatusCode.BadRequest
                && SchemaErrors(ex.Message) is { } errors
            )
        {
            return step with { Errors = errors };
        }
    }

    private static JsonElement? SchemaErrors(string body)
    {
        try
        {
            return
                JsonSerializer.Deserialize<JsonElement>(body)
                    is { ValueKind: JsonValueKind.Object } o
                && o.TryGetProperty("errors", out var errors)
                && errors.ValueKind == JsonValueKind.Object
                ? errors.Clone()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonObject FormValues(OptionsFlowStep step, JsonObject? input)
    {
        var fields = FlowForm.Parse(step.DataSchema);
        var filled = FlowForm.Fill(fields, input);
        if (filled.UnknownFields.Count > 0)
            throw new InvalidOperationException(
                FlowForm.UnknownFields(step.StepId, fields, filled.UnknownFields)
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
            await transport.Abort(flowId, CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            // A flow that can't be aborted stays open until Home Assistant restarts, and holds
            // nothing that blocks a new flow for the same entry.
        }
    }

    public static string Path(IEnumerable<string> steps) => string.Join(" → ", steps);
}
