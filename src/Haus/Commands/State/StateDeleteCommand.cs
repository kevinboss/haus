using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.State;

public sealed class StateDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<StateDeleteCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<entity_id>")]
        [Description("Entity ID to remove from state machine")]
        public required string EntityId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        await client.States.DeleteAsync(settings.EntityId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { deleted = settings.EntityId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.EntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EntityId)
        );

        return 0;
    }
}
