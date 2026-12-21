using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationRemoveCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationRemoveCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID to uninstall (from `haus integration list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationRemoveCommand, Settings>(
            services,
            "remove",
            "Uninstall a config entry",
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

        var result = await client.Integration.RemoveAsync(settings.EntryId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "removed",
                entry_id = settings.EntryId,
                require_restart = result.RequireRestart,
            },
            () =>
            {
                AnsiConsole.MarkupLine(
                    $"[green]Removed[/] [bold]{settings.EntryId.EscapeMarkup()}[/]"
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
