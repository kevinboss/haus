using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public sealed class AutomationUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<AutomationUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> AutomationIdArgument = new("automation_id")
    {
        Description = "Automation entity ID (e.g. automation.morning_routine)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full automation configuration as JSON",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AutomationUpdateCommand, Settings>(
            services,
            "update",
            "Update an automation's configuration",
            result => new Settings
            {
                AutomationId = result.GetRequiredValue(AutomationIdArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            AutomationIdArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string AutomationId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() =>
            EntityKind.Automation.Validate(AutomationId)
            ?? JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var state = await EntityKind.FindStateAsync<AutomationState>(
            client,
            settings.AutomationId,
            cancellationToken
        );
        if (state is null)
        {
            OutputHelper.WriteError(
                settings,
                EntityKind.Automation.NotFound(settings.AutomationId)
            );
            return 1;
        }
        if (state.Attributes.Id is null)
        {
            OutputHelper.WriteError(
                settings,
                EntityKind.Automation.NoConfig(settings.AutomationId)
            );
            return 1;
        }

        var config = JsonInput.ReadAs<AutomationConfig>(
            settings.Data,
            settings.FromFile,
            AutomationConfig.RejectOldKeys
        )!;
        await client.AutomationConfig.SaveAsync(state.Attributes.Id, config, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = settings.AutomationId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.AutomationId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.AutomationId)
        );

        return 0;
    }
}
