using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaGroupGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaGroupGetCommand.Settings>(auth)
{
    private static readonly Argument<int> GroupIdArgument = new("group_id")
    {
        CustomParser = result => Cli.WholeNumber(result) ?? 0,
        Description = "ZHA group ID (from `haus zha group list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaGroupGetCommand, Settings>(
            services,
            "get",
            "Show ZHA Zigbee group details",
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
        var group = await client.Zha.GetGroupAsync(settings.GroupId, cancellationToken);
        if (group is null)
        {
            OutputHelper.WriteError(settings, $"ZHA group '{settings.GroupId}' not found.");
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            group,
            () => WriteHumanOutput(group),
            () => WritePorcelainOutput(group)
        );

        return 0;
    }

    private static void WriteHumanOutput(ZhaGroup group)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Property")
            .AddColumn("Value");

        table.AddRow("[bold]Group ID[/]", group.GroupId.ToString(CultureInfo.InvariantCulture));
        table.AddRow("[bold]Name[/]", group.Name.EscapeMarkup());
        table.AddRow(
            "[bold]Members[/]",
            group.Members.Count == 0
                ? "[dim]none[/]"
                : string.Join(
                    ", ",
                    group.Members.Select(m =>
                        $"{m.Device.DisplayName.EscapeMarkup()} ({m.Device.Ieee.EscapeMarkup()}/{m.EndpointId})"
                    )
                )
        );

        AnsiConsole.Write(table);
    }

    private static void WritePorcelainOutput(ZhaGroup group)
    {
        OutputHelper.WriteKeyValue(
            "group_id",
            group.GroupId.ToString(CultureInfo.InvariantCulture)
        );
        OutputHelper.WriteKeyValue("name", group.Name);
        OutputHelper.WriteKeyValue(
            "members",
            string.Join(",", group.Members.Select(m => $"{m.Device.Ieee}/{m.EndpointId}"))
        );
    }
}
