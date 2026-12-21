using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationReauthCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationReauthCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID with a pending reauth (from `haus integration list`)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Credentials JSON to submit; omit to inspect what the flow is asking for",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read credentials JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationReauthCommand, Settings>(
            services,
            "reauth",
            "Complete a pending reauthentication flow (fixes credential/401 failures)",
            result => new Settings
            {
                EntryId = result.GetRequiredValue(EntryIdArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            EntryIdArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntryId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() => JsonInput.ValidateOptional(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await IntegrationLookup.FindAsync(client, settings.EntryId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, IntegrationLookup.NotFound(settings.EntryId));
            return 1;
        }

        var input = JsonInput.Read(settings.Data, settings.FromFile);

        // Reauth flows are system-initiated: HA creates one when an integration's credentials fail.
        // We can only find and complete it — not start it.
        var flows = await client.Integration.ListInProgressFlowsAsync(cancellationToken);
        var flow = flows.FirstOrDefault(f =>
            f.Context?.EntryId == settings.EntryId && f.Context?.Source == "reauth"
        );

        if (flow is null)
        {
            OutputHelper.WriteError(
                settings,
                $"No reauth flow is pending for '{settings.EntryId}'. HA starts reauth automatically when an "
                    + "integration's credentials fail — there's nothing to re-authenticate right now. To change "
                    + "credentials proactively, use `haus integration reconfigure`."
            );
            return 1;
        }

        var step = await client.Integration.GetFlowAsync(flow.FlowId, cancellationToken);

        if (input is not { } userInput)
        {
            OutputHelper.WriteResult(
                settings,
                ConfigFlow.Masked(step),
                () =>
                {
                    AnsiConsole.MarkupLine(
                        $"[bold]Reauth pending[/] for [bold]{settings.EntryId.EscapeMarkup()}[/] [dim](step: {step.StepId ?? "?"})[/]"
                    );
                    ConfigFlow.WriteInspectBody(
                        step,
                        $"Submit with: haus integration reauth {settings.EntryId} --data '{{...}}'"
                    );
                },
                () => ConfigFlow.WritePorcelainInspect(step)
            );
            return 0;
        }

        var result = await FlowProgress.WaitAsync(
            settings,
            await client.Integration.SubmitFlowAsync(flow.FlowId, userInput, cancellationToken),
            ct => client.Integration.GetFlowAsync(flow.FlowId, ct),
            ct => client.Integration.AbortFlowAsync(flow.FlowId, ct),
            cancellationToken
        );
        return ConfigFlow.WriteResult(settings, result, settings.EntryId, "Re-authenticated");
    }
}
