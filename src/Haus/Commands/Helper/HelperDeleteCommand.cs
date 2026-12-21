using System.CommandLine;
using Haus.Auth;
using Haus.Commands.Entity;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Helper;

public sealed class HelperDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Helper entity ID (e.g. input_boolean.bedtime_lock)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a helper",
            result => new Settings { EntityId = result.GetRequiredValue(EntityIdArgument) },
            EntityIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public override string? Validate() => HelperKinds.Validate(EntityId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var domain = settings.EntityId.Split('.', 2)[0];

        var entry = await RegistryLookup.FindAsync(client, settings.EntityId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, HelperKinds.NotFound(settings.EntityId));
            return 1;
        }

        await client.Helper.DeleteAsync(domain, entry.UniqueId, cancellationToken);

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
