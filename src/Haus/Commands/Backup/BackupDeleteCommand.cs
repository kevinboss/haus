using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Backup;

public sealed class BackupDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<BackupDeleteCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<backup_id>")]
        [Description("Backup ID to delete (from `haus backup list`)")]
        public required string BackupId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Backup.GetAsync(settings.BackupId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, BackupGetCommand.BackupNotFound(settings.BackupId));
            return 1;
        }

        var errors = await client.Backup.DeleteAsync(settings.BackupId, cancellationToken);
        if (errors.Count > 0)
        {
            OutputHelper.WriteError(
                settings,
                $"Could not delete backup {settings.BackupId} from "
                    + string.Join("; ", errors.Select(e => $"{e.Key}: {e.Value}"))
                    + "."
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", backup_id = settings.BackupId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] backup [bold]{settings.BackupId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.BackupId)
        );

        return 0;
    }
}
