using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Integration;

public sealed class IntegrationEnableCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationEnableCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<entry_id>")]
        [Description("Config entry ID (from `haus integration list`)")]
        public required string EntryId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var result = await client.Integration.SetEnabledAsync(
            settings.EntryId,
            true,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "enabled",
                entry_id = settings.EntryId,
                require_restart = result.RequireRestart,
            },
            () =>
            {
                AnsiConsole.MarkupLine(
                    $"[green]Enabled[/] [bold]{settings.EntryId.EscapeMarkup()}[/]"
                );
                if (result.RequireRestart)
                    AnsiConsole.MarkupLine(
                        "[yellow]A Home Assistant restart is required to finish.[/]"
                    );
            },
            () => Console.WriteLine(settings.EntryId)
        );

        return 0;
    }
}
