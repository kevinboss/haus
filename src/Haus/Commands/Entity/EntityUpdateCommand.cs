using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed class EntityUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID to update (e.g. sensor.living_room_temperature)",
    };

    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Set display name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Set icon (e.g. mdi:thermometer)",
        HelpName = "ICON",
    };

    private static readonly Option<string?> AreaOption = new("--area")
    {
        Description = "Set area (e.g. living_room)",
        HelpName = "AREA_ID",
    };

    private static readonly Option<string?> NewIdOption = new("--new-id")
    {
        Description = "Change the entity ID itself",
        HelpName = "ENTITY_ID",
    };

    private static readonly Option<bool> DisableOption = new("--disable")
    {
        Description = "Disable the entity",
    };

    private static readonly Option<bool> EnableOption = new("--enable")
    {
        Description = "Re-enable the entity",
    };

    private static readonly Option<bool> HideOption = new("--hide")
    {
        Description = "Hide the entity from the UI",
    };

    private static readonly Option<bool> ShowOption = new("--show")
    {
        Description = "Unhide the entity",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityUpdateCommand, Settings>(
            services,
            "update",
            "Update an entity's registry fields (name, icon, area, disable, hide, new ID)",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Name = result.GetValue(NameOption),
                Icon = result.GetValue(IconOption),
                AreaId = result.GetValue(AreaOption),
                NewEntityId = result.GetValue(NewIdOption),
                Disable = result.GetValue(DisableOption),
                Enable = result.GetValue(EnableOption),
                Hide = result.GetValue(HideOption),
                Show = result.GetValue(ShowOption),
            },
            EntityIdArgument,
            NameOption,
            IconOption,
            AreaOption,
            NewIdOption,
            DisableOption,
            EnableOption,
            HideOption,
            ShowOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public string? Name { get; init; }

        public string? Icon { get; init; }

        public string? AreaId { get; init; }

        public string? NewEntityId { get; init; }

        public bool Disable { get; init; }

        public bool Enable { get; init; }

        public bool Hide { get; init; }

        public bool Show { get; init; }

        public override string? Validate()
        {
            if (Disable && Enable)
                return "Cannot pass both --disable and --enable.";
            if (Hide && Show)
                return "Cannot pass both --hide and --show.";

            var hasAnyChange =
                Name is not null
                || Icon is not null
                || AreaId is not null
                || NewEntityId is not null
                || Disable
                || Enable
                || Hide
                || Show;
            return hasAnyChange
                ? null
                : "No fields to update. Pass at least one option (--name, --icon, --area, --new-id, --disable, --enable, --hide, --show).";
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

        if (
            settings.Name is not null
            || settings.Icon is not null
            || settings.AreaId is not null
            || settings.NewEntityId is not null
        )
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

        if (settings.Disable)
            await client.EntityRegistry.SetEnabledAsync(
                settings.EntityId,
                false,
                cancellationToken
            );
        if (settings.Enable)
            await client.EntityRegistry.SetEnabledAsync(settings.EntityId, true, cancellationToken);
        if (settings.Hide)
            await client.EntityRegistry.SetHiddenAsync(settings.EntityId, true, cancellationToken);
        if (settings.Show)
            await client.EntityRegistry.SetHiddenAsync(settings.EntityId, false, cancellationToken);

        var finalId = settings.NewEntityId ?? settings.EntityId;

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = finalId },
            () => AnsiConsole.MarkupLine($"[green]Updated[/] [bold]{finalId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(finalId)
        );
        if (settings.NewEntityId is not null)
            OutputHelper.WriteWarning(
                settings,
                EntityRenameIdCommand.StaleReferencesWarning(settings.EntityId)
            );

        return 0;
    }
}
