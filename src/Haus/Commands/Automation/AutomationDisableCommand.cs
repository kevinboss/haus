using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public sealed class AutomationDisableCommand(IAuthService auth, IHassClient client)
    : HausCommand<AutomationDisableCommand.Settings>(auth)
{
    private static readonly Argument<string> AutomationIdArgument = new("automation_id")
    {
        Description = "Automation entity ID (e.g. automation.morning_routine)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AutomationDisableCommand, Settings>(
            services,
            "disable",
            "Disable an automation",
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
            "turn_off",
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
            new { entity_id = settings.AutomationId, state = newState },
            () =>
                AnsiConsole.MarkupLine(
                    $"[yellow]Disabled[/] [bold]{settings.AutomationId.EscapeMarkup()}[/] → [bold]{newState}[/]"
                ),
            () => Console.WriteLine($"{settings.AutomationId}\t{newState}")
        );

        return 0;
    }
}
