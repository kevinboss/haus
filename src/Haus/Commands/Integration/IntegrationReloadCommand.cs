using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Integration;

public sealed class IntegrationReloadCommand(IAuthService auth, IHassClient client)
    : HausCommand<IntegrationReloadCommand.Settings>(auth)
{
    private static readonly Argument<string> EntryIdArgument = new("entry_id")
    {
        Description = "Config entry ID (from `haus integration list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<IntegrationReloadCommand, Settings>(
            services,
            "reload",
            "Reload a config entry (the UI's reload button)",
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
        var entry = await FindAsync(settings.EntryId, cancellationToken);
        if (entry is null)
            return Fail(
                settings,
                $"Config entry not found: {settings.EntryId}. Run `haus integration list` to see them."
            );
        if (entry.DisabledBy is not null)
            return Fail(
                settings,
                $"{settings.EntryId} is disabled, so there is nothing to reload. "
                    + $"Run `haus integration enable {settings.EntryId}`, which loads it."
            );

        var result = await client.Integration.ReloadAsync(settings.EntryId, cancellationToken);

        // Home Assistant answers a reload that leaves the entry unloaded with success too, so
        // only the entry's state afterwards tells whether it worked.
        var reloaded = await FindAsync(settings.EntryId, cancellationToken);
        if (reloaded?.State is { } state && state != LoadedState)
            return Fail(
                settings,
                $"Reloaded {settings.EntryId}, but it is now {state}"
                    + (reloaded.Reason is { } reason ? $": {reason}." : ".")
            );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "reloaded",
                entry_id = settings.EntryId,
                require_restart = result.RequireRestart,
            },
            () =>
            {
                AnsiConsole.MarkupLine(
                    $"[green]Reloaded[/] [bold]{settings.EntryId.EscapeMarkup()}[/]"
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

    private const string LoadedState = "loaded";

    private async Task<ConfigEntry?> FindAsync(string entryId, CancellationToken cancellationToken)
    {
        var entries = await client.Integration.ListAsync(cancellationToken);
        return entries.FirstOrDefault(e => e.EntryId == entryId);
    }

    private static int Fail(Settings settings, string message)
    {
        OutputHelper.WriteError(settings, message);
        return 1;
    }
}
