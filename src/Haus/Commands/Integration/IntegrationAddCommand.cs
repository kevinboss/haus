using System.CommandLine;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationAddCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationAddCommand.Settings>(auth)
{
    private static readonly Argument<string> DomainArgument = new("domain")
    {
        Description = "Integration domain to add (e.g. template, sun, mqtt)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Input JSON for the first step, or with --flow for the step the flow is at",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read the --data JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    private static readonly Option<string[]> StepDataOption = new("--step-data")
    {
        Description =
            "Input JSON for one step of a multi-step flow, by step ID (repeatable), e.g. --step-data user='{\"next_step_id\": \"sensor\"}'. Pass one per visit, in order, when a step repeats.",
        HelpName = "STEP=JSON",
    };

    private static readonly Option<bool> StartOption = new("--start")
    {
        Description =
            "Start the config flow and show its first step without submitting anything. The flow stays open for --flow",
    };

    private static readonly Option<string?> FlowOption = new("--flow")
    {
        Description =
            "Continue a flow from --start: submit --data to the step it is at and show the next one. Without --data, show the step it is at",
        HelpName = "FLOW_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationAddCommand, Settings>(
            services,
            "add",
            "Start a config flow to add an integration or config-entry helper",
            result => new Settings
            {
                Domain = result.GetRequiredValue(DomainArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
                StepData = result.GetValue(StepDataOption) ?? [],
                Start = result.GetValue(StartOption),
                Flow = result.GetValue(FlowOption),
            },
            DomainArgument,
            DataOption,
            FromFileOption,
            StepDataOption,
            StartOption,
            FlowOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Domain { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public string[] StepData { get; init; } = [];

        public bool Start { get; init; }

        public string? Flow { get; init; }

        internal bool HasInput => Data is not null || FromFile is not null || StepData.Length > 0;

        public override string? Validate()
        {
            if (Start && (Flow is not null || HasInput))
                return "--start only starts the flow and shows its first step. Submit input with --flow.";
            if (Flow is not null && StepData.Length > 0)
                return "--step-data goes through the whole flow at once. With --flow, pass the input for the step the flow is at with --data or --from-file.";
            return StepInputs.Validate(StepData) ?? JsonInput.ValidateOptional(Data, FromFile);
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var walker = FlowWalker.ForConfig(client.Integration, settings);
        try
        {
            if (settings.Start)
                return await WriteOutcomeAsync(
                    settings,
                    null,
                    await walker.StartAsync(settings.Domain, cancellationToken),
                    cancellationToken
                );
            if (settings.Flow is not null)
                return await ContinueAsync(settings, walker, settings.Flow, cancellationToken);
            if (settings.HasInput)
                return await WriteWalkAsync(
                    settings,
                    await SubmitAsync(settings, walker, cancellationToken),
                    cancellationToken
                );
            return await InspectAsync(settings, walker, cancellationToken);
        }
        catch (HassApiException ex)
            when (ex.Message.Contains("Invalid handler", StringComparison.OrdinalIgnoreCase))
        {
            OutputHelper.WriteError(
                settings,
                $"Integration '{settings.Domain}' was not found or does not support config flows."
            );
            return 1;
        }
    }

    private async Task<int> InspectAsync(
        Settings settings,
        FlowWalker walker,
        CancellationToken cancellationToken
    )
    {
        var step = await walker.FirstStepAsync(settings.Domain, cancellationToken);
        if (step.Type == "create_entry")
            return await WriteSuccessAsync(settings, new FlowWalk(step, [], []), cancellationToken);
        if (step.Type == "abort")
            return WriteEnded(settings, step);

        var hint = $"Submit with: haus integration add {settings.Domain} --data '{{...}}'";
        if (step.Type == "menu" || step.LastStep != true)
            hint +=
                "\nMore steps may follow. Use --step-data STEP=JSON to submit all steps at once, or --start to go one step per call.";

        OutputHelper.WriteResult(
            settings,
            ConfigFlow.Masked(step),
            humanOutput: () =>
            {
                AnsiConsole.MarkupLine(
                    $"[bold]Add[/] [bold]{settings.Domain.EscapeMarkup()}[/] [dim](step: {(step.StepId ?? "?").EscapeMarkup()})[/]"
                );
                ConfigFlow.WriteInspectBody(step, hint);
            },
            porcelainOutput: () => ConfigFlow.WritePorcelainInspect(step)
        );
        return 0;
    }

    private static Task<FlowWalk> SubmitAsync(
        Settings settings,
        FlowWalker walker,
        CancellationToken cancellationToken
    )
    {
        var inputs = StepInputs.Parse(
            JsonInput.Read(settings.Data, settings.FromFile)?.GetRawText(),
            settings.StepData
        );
        return walker.SubmitAsync(settings.Domain, inputs, cancellationToken);
    }

    private async Task<int> ContinueAsync(
        Settings settings,
        FlowWalker walker,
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
                $"No open config flow {flowId}. It has ended, or Home Assistant restarted since. Start a new one with --start."
            );
        }

        if (
            step.Handler is { ValueKind: JsonValueKind.String } handler
            && !string.Equals(
                handler.GetString(),
                settings.Domain,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return Fail(
                settings,
                $"Flow {flowId} belongs to {handler.GetString()}, not {settings.Domain}."
            );

        if (JsonInput.Read(settings.Data, settings.FromFile) is not { } input)
            return WriteOpenStep(settings, step);

        var next = await walker.ContinueAsync(
            step,
            JsonObject.Create(input) ?? new JsonObject(),
            cancellationToken
        );
        return await WriteOutcomeAsync(settings, step, next, cancellationToken);
    }

    private async Task<int> WriteWalkAsync(
        Settings settings,
        FlowWalk walk,
        CancellationToken cancellationToken
    )
    {
        if (walk.Unused.Count > 0)
            OutputHelper.WriteWarning(
                settings,
                $"Some --step-data input was not used: {string.Join(", ", walk.Unused.Select(u => $"{u.Count} for {u.Step}"))}. "
                    + $"The flow went through {FlowWalker.Path(walk.Steps)}."
            );

        return walk.Step.Type switch
        {
            "create_entry" => await WriteSuccessAsync(settings, walk, cancellationToken),
            "form" => WriteRejected(settings, walk.Step),
            _ => WriteEnded(settings, walk.Step),
        };
    }

    private async Task<int> WriteOutcomeAsync(
        Settings settings,
        OptionsFlowStep? submitted,
        OptionsFlowStep next,
        CancellationToken cancellationToken
    )
    {
        if (next.Type == "create_entry")
            return await WriteSuccessAsync(
                settings,
                new FlowWalk(next, submitted?.StepId is { } s ? [s] : [], []),
                cancellationToken
            );
        if (!FlowWalker.IsOpen(next))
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
                    $"Continue with: haus integration add {settings.Domain} --flow {step.FlowId} --data '{{...}}'"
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

    private async Task<int> WriteSuccessAsync(
        Settings settings,
        FlowWalk walk,
        CancellationToken cancellationToken
    )
    {
        var step = walk.Step;
        var entryId = step.CreatedEntryId;
        var domain = ResultString(step.Result, "domain") ?? settings.Domain;
        var title = step.Title ?? ResultString(step.Result, "title") ?? domain;
        var entityIds = entryId is null ? [] : await FindEntityIdsAsync(entryId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                entry_id = entryId,
                domain,
                title,
                entity_ids = entityIds,
                result = step.Result,
            },
            humanOutput: () =>
            {
                var steps =
                    walk.Steps.Count > 1
                        ? $" [dim](steps: {FlowWalker.Path(walk.Steps).EscapeMarkup()})[/]"
                        : "";
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] [bold]{title.EscapeMarkup()}[/] [dim]({domain.EscapeMarkup()})[/]{steps}"
                );
                if (entryId is not null)
                    AnsiConsole.MarkupLine($"  [dim]Entry ID[/]  {entryId.EscapeMarkup()}");
                if (entityIds.Count > 0)
                    AnsiConsole.MarkupLine(
                        $"  [dim]Entities[/]  {string.Join(", ", entityIds).EscapeMarkup()}"
                    );
            },
            porcelainOutput: () => Console.WriteLine(entryId ?? "")
        );
        return 0;
    }

    private async Task<IReadOnlyList<string>> FindEntityIdsAsync(
        string entryId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var entities = await client.EntityRegistry.ListAsync(cancellationToken);
            return entities
                .Where(e => e.ConfigEntryId == entryId)
                .Select(e => e.EntityId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            return [];
        }
    }

    private static string? ResultString(JsonElement? result, string property) =>
        result is { ValueKind: JsonValueKind.Object } obj
        && obj.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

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
            step.Type switch
            {
                "abort" => $"Flow aborted: {step.Reason ?? "unknown reason"}",
                "external_step" =>
                    "This integration uses a browser-based (OAuth) step that can't be completed from the CLI. "
                        + $"Open this URL to finish, then re-run:\n{step.Url ?? "(no URL provided)"}",
                _ => $"Unexpected flow result type: {step.Type}",
            }
        );

    private static int Fail(Settings settings, string message)
    {
        OutputHelper.WriteError(settings, message);
        return 1;
    }
}
