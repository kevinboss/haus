using System.CommandLine;
using System.Net;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.State;

public sealed class StateDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<StateDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID to remove from state machine",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<StateDeleteCommand, Settings>(
            services,
            "delete",
            "Remove an entity from the state machine",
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
        try
        {
            await client.States.DeleteAsync(settings.EntityId, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            OutputHelper.WriteError(settings, EntityKind.EntityNotFound(settings.EntityId));
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = settings.EntityId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.EntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EntityId)
        );

        return 0;
    }
}
