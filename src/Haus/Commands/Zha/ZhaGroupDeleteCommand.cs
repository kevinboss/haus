using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaGroupDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaGroupDeleteCommand.Settings>(auth)
{
    private static readonly Argument<int> GroupIdArgument = new("group_id")
    {
        CustomParser = result => Cli.WholeNumber(result) ?? 0,
        Description = "ZHA group ID (from `haus zha group list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaGroupDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a ZHA Zigbee group",
            result => new Settings { GroupId = result.GetRequiredValue(GroupIdArgument) },
            GroupIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required int GroupId { get; init; }

        public override string? Validate() =>
            GroupId <= 0 ? "group_id must be a positive integer." : null;
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        await client.Zha.DeleteGroupAsync(settings.GroupId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", group_id = settings.GroupId },
            () =>
                AnsiConsole.MarkupLine($"[green]Deleted[/] ZHA group [bold]{settings.GroupId}[/]"),
            () => Console.WriteLine(settings.GroupId)
        );

        return 0;
    }
}
