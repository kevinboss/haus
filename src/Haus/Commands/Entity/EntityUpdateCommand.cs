using System.CommandLine;
using System.Text.RegularExpressions;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed partial class EntityUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityUpdateCommand.Settings>(auth)
{
    [GeneratedRegex(@"^[a-z0-9_]+\.[a-z0-9_]+\z")]
    private static partial Regex EntityIdRegex { get; }

    private static string StaleReferencesWarning(string oldEntityId) =>
        $"Home Assistant does not update references to {oldEntityId}. Check automations, scripts, groups, template entities, and dashboards for leftover uses.";

    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID to update (e.g. sensor.living_room_temperature)",
    };

    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Set display name. Pass empty to revert to the integration's name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Set icon (e.g. mdi:thermometer). Pass empty to clear",
        HelpName = "ICON",
    };

    private static readonly Option<string?> AreaOption = new("--area")
    {
        Description = "Set area (e.g. living_room). Pass empty to clear",
        HelpName = "AREA_ID",
    };

    private static readonly Option<string?> NewIdOption = new("--new-id")
    {
        Description = "Change the entity ID itself (must share the same domain)",
        HelpName = "ENTITY_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityUpdateCommand, Settings>(
            services,
            "update",
            "Update an entity's registry fields (name, icon, area, new ID)",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Name = result.GetValue(NameOption),
                Icon = result.GetValue(IconOption),
                AreaId = result.GetValue(AreaOption),
                NewEntityId = result.GetValue(NewIdOption),
            },
            EntityIdArgument,
            NameOption,
            IconOption,
            AreaOption,
            NewIdOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public string? Name { get; init; }

        public string? Icon { get; init; }

        public string? AreaId { get; init; }

        public string? NewEntityId { get; init; }

        public override string? Validate()
        {
            if (EntityKind.ValidateEntityId(EntityId) is { } entityError)
                return entityError;

            if (NewEntityId is not null)
            {
                if (!EntityIdRegex.IsMatch(NewEntityId))
                    return $"'{NewEntityId}' is not a valid entity ID. Expected <domain>.<object_id> with lowercase letters, digits, and underscores only.";

                var oldDomain = EntityId.Split('.', 2)[0];
                var newDomain = NewEntityId.Split('.', 2)[0];
                if (oldDomain != newDomain)
                    return $"Domain prefix must match: cannot rename {oldDomain}.* to {newDomain}.*.";
            }

            var hasAnyChange =
                Name is not null
                || Icon is not null
                || AreaId is not null
                || NewEntityId is not null;
            return hasAnyChange
                ? null
                : "No fields to update. Pass at least one option (--name, --icon, --area, --new-id).";
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await RegistryLookup.FindAsync(client, settings.EntityId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, RegistryLookup.NotFound(settings.EntityId));
            return 1;
        }

        await client.EntityRegistry.UpdateAsync(
            settings.EntityId,
            new(
                Name: settings.Name,
                Icon: settings.Icon,
                AreaId: settings.AreaId,
                NewEntityId: settings.NewEntityId
            ),
            cancellationToken
        );

        var finalId = settings.NewEntityId ?? settings.EntityId;

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = finalId },
            () => AnsiConsole.MarkupLine($"[green]Updated[/] [bold]{finalId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(finalId)
        );
        if (settings.NewEntityId is not null)
            OutputHelper.WriteWarning(settings, StaleReferencesWarning(settings.EntityId));

        return 0;
    }
}
