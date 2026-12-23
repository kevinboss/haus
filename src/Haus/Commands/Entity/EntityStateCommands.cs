using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public abstract class EntityStateCommand(
    IAuthService auth,
    IHassClient client,
    EntityRegistryUpdate update,
    string pastTense,
    string color
) : HausCommand<EntityStateCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID (e.g. sensor.living_room_temperature)",
    };

    protected static Command Define<TCommand>(
        IServiceProvider services,
        string name,
        string description
    )
        where TCommand : EntityStateCommand =>
        Cli.Define<TCommand, Settings>(
            services,
            name,
            description,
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

        await client.EntityRegistry.UpdateAsync(settings.EntityId, update, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = pastTense.ToLowerInvariant(), entity_id = settings.EntityId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[{color}]{pastTense}[/] [bold]{settings.EntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EntityId)
        );

        return 0;
    }
}

public sealed class EntityEnableCommand(IAuthService auth, IHassClient client)
    : EntityStateCommand(auth, client, new(Disabled: false), "Enabled", "green")
{
    public static Command Define(IServiceProvider services) =>
        Define<EntityEnableCommand>(services, "enable", "Re-enable a disabled entity");
}

public sealed class EntityDisableCommand(IAuthService auth, IHassClient client)
    : EntityStateCommand(auth, client, new(Disabled: true), "Disabled", "yellow")
{
    public static Command Define(IServiceProvider services) =>
        Define<EntityDisableCommand>(services, "disable", "Disable an entity");
}

public sealed class EntityHideCommand(IAuthService auth, IHassClient client)
    : EntityStateCommand(auth, client, new(Hidden: true), "Hidden", "yellow")
{
    public static Command Define(IServiceProvider services) =>
        Define<EntityHideCommand>(services, "hide", "Hide an entity from the UI");
}

public sealed class EntityShowCommand(IAuthService auth, IHassClient client)
    : EntityStateCommand(auth, client, new(Hidden: false), "Shown", "green")
{
    public static Command Define(IServiceProvider services) =>
        Define<EntityShowCommand>(services, "show", "Unhide a hidden entity");
}
