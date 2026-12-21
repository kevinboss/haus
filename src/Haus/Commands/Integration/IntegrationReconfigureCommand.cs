using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationReconfigureCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationReconfigureCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID to reconfigure (from `haus integration list`)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "New settings JSON to submit; omit to inspect what the flow is asking for",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read settings JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationReconfigureCommand, Settings>(
            services,
            "reconfigure",
            "Change a config entry's connection settings (host, credentials)",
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
        var input = JsonInput.Read(settings.Data, settings.FromFile);

        // Reconfigure is user-startable, but needs the integration domain (handler) to begin.
        var entry = await IntegrationLookup.FindAsync(client, settings.EntryId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, IntegrationLookup.NotFound(settings.EntryId));
            return 1;
        }

        var step = await client.Integration.StartReconfigureAsync(
            entry.Domain,
            settings.EntryId,
            cancellationToken
        );
        if (step.Type == "abort")
        {
            OutputHelper.WriteError(
                settings,
                $"Reconfigure not available: {step.Reason ?? "unknown reason"}"
            );
            return 1;
        }

        if (input is not { } userInput)
        {
            OutputHelper.WriteResult(
                settings,
                ConfigFlow.Masked(step),
                () =>
                {
                    AnsiConsole.MarkupLine(
                        $"[bold]Reconfigure[/] [bold]{entry.Domain.EscapeMarkup()}[/] [dim](step: {step.StepId ?? "?"})[/]"
                    );
                    ConfigFlow.WriteInspectBody(
                        step,
                        $"Submit with: haus integration reconfigure {settings.EntryId} --data '{{...}}'"
                    );
                },
                () => ConfigFlow.WritePorcelainInspect(step)
            );

            // We started this flow just to look — don't leave it dangling in HA.
            try
            {
                await client.Integration.AbortFlowAsync(step.FlowId, cancellationToken);
            }
            catch
            { /* best-effort cleanup */
            }
            return 0;
        }

        var result = await FlowProgress.WaitAsync(
            settings,
            await client.Integration.SubmitFlowAsync(step.FlowId, userInput, cancellationToken),
            ct => client.Integration.GetFlowAsync(step.FlowId, ct),
            ct => client.Integration.AbortFlowAsync(step.FlowId, ct),
            cancellationToken
        );
        return ConfigFlow.WriteResult(settings, result, settings.EntryId, "Reconfigured");
    }
}
