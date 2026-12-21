using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public sealed class AutomationDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<AutomationDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> AutomationIdArgument = new("automation_id")
    {
        Description = "Automation entity ID (e.g. automation.morning_routine)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AutomationDeleteCommand, Settings>(
            services,
            "delete",
            "Delete an automation",
            result => new Settings { AutomationId = result.GetRequiredValue(AutomationIdArgument) },
            AutomationIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string AutomationId { get; init; }

        public override string? Validate() => EntityKind.Automation.Validate(AutomationId);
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

        await client.AutomationConfig.DeleteAsync(state.Attributes.Id, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = settings.AutomationId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.AutomationId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.AutomationId)
        );

        return 0;
    }
}
