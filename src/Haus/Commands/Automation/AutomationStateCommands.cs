using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public abstract class AutomationStateCommand(
    IAuthService auth,
    IHassClient client,
    string service,
    string pastTense,
    string color
) : HausCommand<AutomationStateCommand.Settings>(auth)
{
    private static readonly Argument<string> AutomationIdArgument = new("automation_id")
    {
        Description = "Automation entity ID (e.g. automation.morning_routine)",
    };

    protected static Command Define<TCommand>(
        IServiceProvider services,
        string name,
        string description
    )
        where TCommand : AutomationStateCommand =>
        Cli.Define<TCommand, Settings>(
            services,
            name,
            description,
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
        if (!await EntityKind.ExistsAsync(client, settings.AutomationId, cancellationToken))
        {
            OutputHelper.WriteError(
                settings,
                EntityKind.Automation.NotFound(settings.AutomationId)
            );
            return 1;
        }

        await client.Services.CallAsync(
            "automation",
            service,
            new { entity_id = settings.AutomationId },
            cancellationToken
        );

        var state = await client.States.GetAsync<JsonElement>(
            settings.AutomationId,
            cancellationToken
        );
        var newState = state.GetProperty("state").GetString() ?? "unknown";

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = pastTense.ToLowerInvariant(),
                entity_id = settings.AutomationId,
                state = newState,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[{color}]{pastTense}[/] [bold]{settings.AutomationId.EscapeMarkup()}[/] → [bold]{newState}[/]"
                ),
            () => Console.WriteLine($"{settings.AutomationId}\t{newState}")
        );

        return 0;
    }
}

public sealed class AutomationEnableCommand(IAuthService auth, IHassClient client)
    : AutomationStateCommand(auth, client, "turn_on", "Enabled", "green")
{
    public static Command Define(IServiceProvider services) =>
        Define<AutomationEnableCommand>(services, "enable", "Enable an automation");
}

public sealed class AutomationDisableCommand(IAuthService auth, IHassClient client)
    : AutomationStateCommand(auth, client, "turn_off", "Disabled", "yellow")
{
    public static Command Define(IServiceProvider services) =>
        Define<AutomationDisableCommand>(services, "disable", "Disable an automation");
}

public sealed class AutomationToggleCommand(IAuthService auth, IHassClient client)
    : AutomationStateCommand(auth, client, "toggle", "Toggled", "green")
{
    public static Command Define(IServiceProvider services) =>
        Define<AutomationToggleCommand>(services, "toggle", "Toggle an automation on/off");
}
