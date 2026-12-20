using System.ComponentModel;
using System.Text.Json;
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
            "Options JSON for the first step. Fields you leave out keep their current values"
        )]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read the first step's JSON from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        [CommandOption("--step-data <STEP=JSON>")]
        [Description(
            "Options JSON for one step of a multi-step flow, by step ID (repeatable), e.g. --step-data Lan='{\"cache_size\": 5}'"
        )]
        public string[] StepData { get; init; } = [];

        public override ValidationResult Validate()
        {
            if (StepData.Length == 0 && Data is null && FromFile is null)
                return ValidationResult.Error(
                    "Provide --data <JSON>, --from-file <PATH> or --step-data <STEP=JSON>. "
                        + "`haus integration get <entry_id>` shows the fields."
                );
            return StepInputs.Validate(StepData) is { } error
                ? ValidationResult.Error(error)
                : JsonInput.ValidateOptional(Data, FromFile);
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var inputs = StepInputs.Parse(
            TextInput.Resolve(settings.Data, settings.FromFile),
            settings.StepData
        );
        var walk = await new OptionsFlowWalker(client.Integration).SubmitAsync(
            settings.EntryId,
            inputs,
            cancellationToken
        );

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
            "abort" => Fail(settings, $"Flow aborted: {walk.Step.Reason ?? "unknown reason"}"),
            _ => Fail(settings, $"Unexpected flow result type: {walk.Step.Type}"),
        };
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

    private static int WriteRejected(Settings settings, OptionsFlowStep step) =>
        Fail(
            settings,
            step.Errors is { ValueKind: JsonValueKind.Object } errors
            && errors.EnumerateObject().Any()
                ? $"Step '{step.StepId}' rejected the input: {errors}. Nothing was saved."
                : $"Step '{step.StepId}' came back without saying why. Nothing was saved."
        );

    private static int Fail(Settings settings, string message)
    {
        OutputHelper.WriteError(settings, message);
        return 1;
    }
}
