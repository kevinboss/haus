using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed class EntityDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID to remove from the registry",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityDeleteCommand, Settings>(
            services,
            "delete",
            "Remove an entity from the registry",
            result => new Settings { EntityId = result.GetRequiredValue(EntityIdArgument) },
            EntityIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public override string? Validate() => EntityKind.ValidateEntityId(EntityId);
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

        await client.EntityRegistry.RemoveAsync(settings.EntityId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = settings.EntityId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Removed[/] [bold]{settings.EntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EntityId)
        );

        return 0;
    }
}
