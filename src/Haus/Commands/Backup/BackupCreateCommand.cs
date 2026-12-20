using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Backup;

public sealed class BackupCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<BackupCreateCommand.Settings>(auth)
{
    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Name for the backup (Supervisor generates one if omitted)",
        HelpName = "NAME",
    };

    private static readonly Option<bool> PartialOption = new("--partial")
    {
        Description =
            "Back up Home Assistant config only (no database/add-ons); default is a full backup",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<BackupCreateCommand, Settings>(
            services,
            "create",
            "Create a backup (--partial for config-only, else full)",
            result => new Settings
            {
                Name = result.GetValue(NameOption),
                Partial = result.GetValue(PartialOption),
            },
            NameOption,
            PartialOption
        );

    public sealed record Settings : HausSettings
    {
        public string? Name { get; init; }

        public bool Partial { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var result = await client.Backup.CreateAsync(
            settings.Name,
            full: !settings.Partial,
            cancellationToken
        );
        var job = result.BackupJobId ?? "";

        OutputHelper.WriteResult(
            settings,
            result,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Started[/] {(settings.Partial ? "partial" : "full")} backup [dim](job {job.EscapeMarkup()})[/] — runs in the background; check `haus backup list`"
                ),
            () => Console.WriteLine(job)
        );

        return 0;
    }
}
