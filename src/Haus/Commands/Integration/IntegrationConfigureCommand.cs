using System.ComponentModel;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Integration;

public sealed class IntegrationConfigureCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationConfigureCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<entry_id>")]
        [Description("Config entry ID (from `haus integration list`)")]
        public required string EntryId { get; init; }

        [CommandOption("--data <JSON>")]
        [Description(
            "Options JSON for the first step, or with --flow for the step the flow is at. Fields you leave out keep their current values"
        )]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read the --data JSON from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        [CommandOption("--step-data <STEP=JSON>")]
        [Description(
            "Options JSON for one step of a multi-step flow, by step ID (repeatable), e.g. --step-data Lan='{\"cache_size\": 5}'"
        )]
        public string[] StepData { get; init; } = [];

        [CommandOption("--start")]
        [Description(
            "Start the options flow and show its first step without submitting anything. The flow stays open for --flow"
        )]
        public bool Start { get; init; }

        [CommandOption("--flow <FLOW_ID>")]
        [Description(
            "Continue a flow from --start: submit --data to the step it is at and show the next one. Without --data, show the step it is at"
        )]
        public string? Flow { get; init; }

        internal bool HasInput => Data is not null || FromFile is not null || StepData.Length > 0;

        public override ValidationResult Validate()
        {
            if (Start && (Flow is not null || HasInput))
                return ValidationResult.Error(
                    "--start only starts the flow and shows its first step. Submit input with --flow."
                );
            if (Flow is not null && StepData.Length > 0)
                return ValidationResult.Error(
                    "--step-data goes through the whole flow at once. With --flow, pass the input for the step the flow is at with --data or --from-file."
                );
            return StepInputs.Validate(StepData) is { } error
                ? ValidationResult.Error(error)
                : JsonInput.ValidateOptional(Data, FromFile);
        }
    }

    protected override bool ShowsSpinner(Settings settings) =>
        settings.Start || settings.Flow is not null || settings.HasInput;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var walker = new OptionsFlowWalker(client.Integration);
        if (settings.Start)
            return WriteOutcome(
                settings,
                null,
                await walker.StartAsync(settings.EntryId, cancellationToken)
            );
        if (settings.Flow is not null)
            return await ContinueAsync(settings, walker, settings.Flow, cancellationToken);
        if (settings.HasInput)
            return WriteWalk(settings, await SubmitAsync(settings, walker, cancellationToken));
        if (!CanAsk(settings))
            return Fail(
                settings,
                "Provide --data <JSON>, --from-file <PATH> or --step-data <STEP=JSON>, or use --start to go through the flow one step at a time. "
                    + "In a terminal, run it without input to be asked for each field. "
                    + "`haus integration get <entry_id>` shows the fields of the first step."
            );

        var walk = await walker.AskAsync(
            settings.EntryId,
            (step, ct) => FlowPrompt.AskAsync(AnsiConsole.Console, step, ct),
            cancellationToken
        );
        return WriteWalk(settings, walk);
    }

    private static bool CanAsk(Settings settings) =>
        !settings.Json && !settings.Porcelain && AnsiConsole.Profile.Capabilities.Interactive;

    private static Task<FlowWalk> SubmitAsync(
        Settings settings,
        OptionsFlowWalker walker,
        CancellationToken cancellationToken
    )
    {
        var inputs = StepInputs.Parse(
            JsonInput.Read(settings.Data, settings.FromFile)?.GetRawText(),
            settings.StepData
        );
        return walker.SubmitAsync(settings.EntryId, inputs, cancellationToken);
    }

    private static async Task<int> ContinueAsync(
        Settings settings,
        OptionsFlowWalker walker,
        string flowId,
        CancellationToken cancellationToken
    )
    {
        OptionsFlowStep step;
        try
        {
            step = await walker.CurrentStepAsync(flowId, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return Fail(
                settings,
                $"No open options flow {flowId}. It has ended, or Home Assistant restarted since. Start a new one with --start."
            );
        }

        if (
            step.Handler is { ValueKind: JsonValueKind.String } handler
            && handler.GetString() != settings.EntryId
        )
            return Fail(
                settings,
                $"Flow {flowId} belongs to config entry {handler.GetString()}, not {settings.EntryId}."
            );

        if (JsonInput.Read(settings.Data, settings.FromFile) is not { } input)
            return WriteOpenStep(settings, step);

        var next = await walker.ContinueAsync(
            step,
            JsonObject.Create(input) ?? new JsonObject(),
            cancellationToken
        );
        return WriteOutcome(settings, step, next);
    }

    private static int WriteWalk(Settings settings, FlowWalk walk)
    {
        if (walk.UnusedSteps.Count > 0)
            OutputHelper.WriteWarning(
                settings,
                $"The flow had no step {string.Join(", ", walk.UnusedSteps)}, so that input was not used. "
                    + $"It went through {OptionsFlowWalker.Path(walk.Steps)}."
            );

        return walk.Step.Type switch
        {
            "create_entry" => WriteSuccess(settings, walk),
            "form" => WriteRejected(settings, walk.Step),
            _ => WriteEnded(settings, walk.Step),
        };
    }

    // The result of one submitted step (or of none, after --start), with the flow left open
    // when it goes on.
    private static int WriteOutcome(
        Settings settings,
        OptionsFlowStep? submitted,
        OptionsFlowStep next
    )
    {
        if (next.Type == "create_entry")
            return WriteSuccess(settings, new FlowWalk(next, [submitted?.StepId ?? ""], []));
        if (!OptionsFlowWalker.IsOpen(next))
            return WriteEnded(settings, next);
        if (submitted is null || next.StepId != submitted.StepId || !HasErrors(next))
            return WriteOpenStep(settings, next);

        OutputHelper.WriteError(
            settings,
            $"Step '{next.StepId}' rejected the input: {next.Errors}. The flow is still open: submit again with --flow {next.FlowId}."
        );
        WriteOpenStep(settings, next);
        return 1;
    }

    private static int WriteOpenStep(Settings settings, OptionsFlowStep step)
    {
        OutputHelper.WriteResult(
            settings,
            ConfigFlow.Masked(step),
            humanOutput: () =>
            {
                AnsiConsole.MarkupLine(
                    $"[bold]Step {(step.StepId ?? "?").EscapeMarkup()}[/] [dim](flow {step.FlowId.EscapeMarkup()})[/]"
                );
                ConfigFlow.WriteInspectBody(
                    step,
                    $"Continue with: haus integration configure {settings.EntryId} --flow {step.FlowId} --data '{{...}}'"
                );
            },
            porcelainOutput: () =>
            {
                OutputHelper.WriteKeyValue("flow_id", step.FlowId);
                OutputHelper.WriteKeyValue("step_id", step.StepId ?? "");
                OutputHelper.WriteKeyValue("type", step.Type);
                Console.WriteLine();
                ConfigFlow.WritePorcelainInspect(step);
            }
        );
        return 0;
    }

    private static int WriteSuccess(Settings settings, FlowWalk walk)
    {
        OutputHelper.WriteResult(
            settings,
            walk.Step,
            humanOutput: () =>
            {
                var steps =
                    walk.Steps.Count > 1
                        ? $" [dim](steps: {OptionsFlowWalker.Path(walk.Steps).EscapeMarkup()})[/]"
                        : "";
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] options for [bold]{settings.EntryId.EscapeMarkup()}[/]{steps}"
                );
                if (walk.Step.Data is { ValueKind: JsonValueKind.Object } data)
                {
                    foreach (var prop in data.EnumerateObject())
                        AnsiConsole.MarkupLine(
                            $"  [dim]{prop.Name.EscapeMarkup()}[/] = {Shown(prop).EscapeMarkup()}"
                        );
                }
            },
            porcelainOutput: () => Console.WriteLine(settings.EntryId)
        );
        return 0;
    }

    private static string Shown(JsonProperty option) =>
        FlowForm.IsSecretName(option.Name)
        && option.Value.ValueKind == JsonValueKind.String
        && option.Value.GetString() is { Length: > 0 }
            ? FlowForm.Masked
            : option.Value.ToString();

    private static bool HasErrors(OptionsFlowStep step) =>
        step.Errors is { ValueKind: JsonValueKind.Object } errors && errors.EnumerateObject().Any();

    private static int WriteRejected(Settings settings, OptionsFlowStep step) =>
        Fail(
            settings,
            HasErrors(step)
                ? $"Step '{step.StepId}' rejected the input: {step.Errors}. Nothing was saved."
                : $"Step '{step.StepId}' came back without saying why. Nothing was saved."
        );

    private static int WriteEnded(Settings settings, OptionsFlowStep step) =>
        Fail(
            settings,
            step.Type == "abort"
                ? $"Flow aborted: {step.Reason ?? "unknown reason"}"
                : $"Unexpected flow result type: {step.Type}"
        );

    private static int Fail(Settings settings, string message)
    {
        OutputHelper.WriteError(settings, message);
        return 1;
    }
}
