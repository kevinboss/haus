using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Area;

public sealed class AreaDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<AreaDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> AreaIdArgument = new("area_id")
    {
        Description = "Area ID to delete from the registry",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AreaDeleteCommand, Settings>(
            services,
            "delete",
            "Delete an area",
            result => new Settings { AreaId = result.GetRequiredValue(AreaIdArgument) },
            AreaIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string AreaId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Area.GetAsync(settings.AreaId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, $"Area '{settings.AreaId}' not found in registry.");
            return 1;
        }

        await client.Area.DeleteAsync(settings.AreaId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", id = settings.AreaId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.AreaId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.AreaId)
        );

        return 0;
    }
}
