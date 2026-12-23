using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zone;

public sealed class ZoneDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZoneDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> ZoneIdArgument = new("zone_id")
    {
        Description = "Zone entity ID (e.g. zone.work)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZoneDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a zone",
            result => new Settings { ZoneId = result.GetRequiredValue(ZoneIdArgument) },
            ZoneIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string ZoneId { get; init; }

        public override string? Validate() => EntityKind.Zone.Validate(ZoneId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = ZoneUpdateCommand.StripPrefix(settings.ZoneId);
        if (objectId == "home")
        {
            OutputHelper.WriteError(
                settings,
                "zone.home is linked to Home Assistant's installation config and cannot be deleted."
            );
            return 1;
        }

        var entityId = $"{EntityKind.Zone.Domain}.{objectId}";
        if (await EntityKind.FindStateAsync<ZoneState>(client, entityId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Zone.NotFound(entityId));
            return 1;
        }

        await client.Zone.DeleteAsync(objectId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = entityId },
            () => AnsiConsole.MarkupLine($"[green]Deleted[/] [bold]{entityId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(entityId)
        );
        return 0;
    }
}
