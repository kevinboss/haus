using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationDisableCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationDisableCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID (from `haus integration list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationDisableCommand, Settings>(
            services,
            "disable",
            "Disable a config entry without removing it",
            result => new Settings { EntryId = result.GetRequiredValue(EntryIdArgument) },
            EntryIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntryId { get; init; }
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

        var result = await client.Integration.SetEnabledAsync(
            settings.EntryId,
            false,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "disabled",
                entry_id = settings.EntryId,
                require_restart = result.RequireRestart,
            },
            () =>
            {
                AnsiConsole.MarkupLine(
                    $"[green]Disabled[/] [bold]{settings.EntryId.EscapeMarkup()}[/]"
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
