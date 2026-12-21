using System.CommandLine;
using System.Text.RegularExpressions;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed partial class EntityRenameIdCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityRenameIdCommand.Settings>(auth)
{
    internal static string StaleReferencesWarning(string oldEntityId) =>
        $"Home Assistant does not update references to {oldEntityId}. Check automations, scripts, groups, template entities, and dashboards for leftover uses.";

    [GeneratedRegex(@"^[a-z0-9_]+\.[a-z0-9_]+\z")]
    private static partial Regex EntityIdRegex { get; }

    private static readonly Argument<string> OldEntityIdArgument = new("old_entity_id")
    {
        Description = "Current entity ID (e.g. automation.sunday_morning_cleaning)",
    };

    private static readonly Argument<string> NewEntityIdArgument = new("new_entity_id")
    {
        Description = "Replacement entity ID (must share the same domain)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityRenameIdCommand, Settings>(
            services,
            "rename-id",
            "Rename an entity's ID (references elsewhere are not updated)",
            result => new Settings
            {
                OldEntityId = result.GetRequiredValue(OldEntityIdArgument),
                NewEntityId = result.GetRequiredValue(NewEntityIdArgument),
            },
            OldEntityIdArgument,
            NewEntityIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string OldEntityId { get; init; }

        public required string NewEntityId { get; init; }

        public override string? Validate()
        {
            if (!EntityIdRegex.IsMatch(NewEntityId))
                return $"'{NewEntityId}' is not a valid entity ID. Expected <domain>.<object_id> with lowercase letters, digits, and underscores only.";

            var oldDomain = OldEntityId.Split('.', 2)[0];
            var newDomain = NewEntityId.Split('.', 2)[0];
            if (oldDomain != newDomain)
                return $"Domain prefix must match: cannot rename {oldDomain}.* to {newDomain}.*.";

            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await RegistryLookup.FindAsync(client, settings.OldEntityId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, RegistryLookup.NotFound(settings.OldEntityId));
            return 1;
        }

        await client.EntityRegistry.UpdateAsync(
            settings.OldEntityId,
            new(NewEntityId: settings.NewEntityId),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "renamed",
                from = settings.OldEntityId,
                to = settings.NewEntityId,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Renamed[/] [bold]{settings.OldEntityId.EscapeMarkup()}[/] → [bold]{settings.NewEntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine($"{settings.OldEntityId}\t{settings.NewEntityId}")
        );
        OutputHelper.WriteWarning(settings, StaleReferencesWarning(settings.OldEntityId));

        return 0;
    }
}
