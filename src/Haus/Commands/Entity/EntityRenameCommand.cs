using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed class EntityRenameCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityRenameCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID to rename (e.g. sensor.living_room_temperature)",
    };

    private static readonly Argument<string> NameArgument = new("name")
    {
        Description = "New display name",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityRenameCommand, Settings>(
            services,
            "rename",
            "Rename an entity's display name",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Name = result.GetRequiredValue(NameArgument),
            },
            EntityIdArgument,
            NameArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public required string Name { get; init; }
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
            new(Name: settings.Name),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "renamed",
                entity_id = settings.EntityId,
                name = settings.Name,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Renamed[/] [bold]{settings.EntityId.EscapeMarkup()}[/] to [bold]{settings.Name.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine($"{settings.EntityId}\t{settings.Name}")
        );

        return 0;
    }
}
