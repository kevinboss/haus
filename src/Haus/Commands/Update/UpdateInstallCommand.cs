using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Update;

public sealed class UpdateInstallCommand(IAuthService auth, IHassClient client)
    : HausCommand<UpdateInstallCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Update entity ID (e.g. update.home_assistant_core_update)",
    };

    private static readonly Option<string?> VersionOption = new("--version")
    {
        Description = "Install a specific version (defaults to latest)",
        HelpName = "VERSION",
    };

    private static readonly Option<bool> BackupOption = new("--backup")
    {
        Description = "Create a backup before installing (if supported by the integration)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<UpdateInstallCommand, Settings>(
            services,
            "install",
            "Install an available update",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Version = result.GetValue(VersionOption),
                Backup = result.GetValue(BackupOption),
            },
            EntityIdArgument,
            VersionOption,
            BackupOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public string? Version { get; init; }

        public bool Backup { get; init; }

        public override string? Validate() => EntityKind.Update.Validate(EntityId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var preflight = await EntityKind.FindStateAsync<UpdateState>(
            client,
            settings.EntityId,
            cancellationToken
        );
        if (preflight is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Update.NotFound(settings.EntityId));
            return 1;
        }
        if ((preflight.Attributes.SupportedFeatures & UpdateEntityFeature.Install) == 0)
        {
            OutputHelper.WriteError(
                settings,
                $"{settings.EntityId} is read-only — this update entity does not support install. "
                    + "Upgrade via the device or integration itself."
            );
            return 1;
        }
        if (
            settings.Version is not null
            && (preflight.Attributes.SupportedFeatures & UpdateEntityFeature.SpecificVersion) == 0
        )
        {
            OutputHelper.WriteError(
                settings,
                $"{settings.EntityId} does not support installing a specific version. Omit --version to install the latest."
            );
            return 1;
        }
        if (
            settings.Backup
            && (preflight.Attributes.SupportedFeatures & UpdateEntityFeature.Backup) == 0
        )
        {
            OutputHelper.WriteError(
                settings,
                $"{settings.EntityId} does not support pre-install backups. Omit --backup."
            );
            return 1;
        }

        var data = new Dictionary<string, object> { ["entity_id"] = settings.EntityId };
        if (!string.IsNullOrEmpty(settings.Version))
            data["version"] = settings.Version;
        if (settings.Backup)
            data["backup"] = true;

        await client.Services.CallAsync("update", "install", data, cancellationToken);

        var state = await client.States.GetAsync<UpdateState>(settings.EntityId, cancellationToken);
        var title = state.Attributes.Title ?? state.Attributes.FriendlyName ?? settings.EntityId;
        var target = settings.Version ?? state.Attributes.LatestVersion ?? "latest";

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "installed",
                entity_id = settings.EntityId,
                installed_version = state.Attributes.InstalledVersion,
                target_version = target,
                in_progress = state.Attributes.InProgress,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Install requested[/] [bold]{title.EscapeMarkup()}[/] → [bold]{target.EscapeMarkup()}[/]"
                ),
            () => OutputHelper.WriteKeyValue(settings.EntityId, target)
        );

        return 0;
    }
}
