using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaGroupListCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaGroupListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaGroupListCommand, Settings>(
            services,
            "list",
            "List ZHA Zigbee groups",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var groups = await client.Zha.ListGroupsAsync(cancellationToken);
        var sorted = groups
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.GroupId)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            sorted,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn(new TableColumn("Group ID").RightAligned().NoWrap())
                    .AddColumn("Name")
                    .AddColumn("Members");

                foreach (var group in sorted)
                {
                    var members =
                        group.Members.Count == 0
                            ? "[dim]none[/]"
                            : string.Join(
                                ", ",
                                group.Members.Select(m =>
                                    $"{m.Device.DisplayName.EscapeMarkup()} ({m.Device.Ieee.EscapeMarkup()}/{m.EndpointId})"
                                )
                            );
                    table.AddRow(
                        group.GroupId.ToString(CultureInfo.InvariantCulture),
                        group.Name.EscapeMarkup(),
                        members
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(sorted.Count, "group")}[/]");
            },
            () =>
                OutputHelper.WriteColumns(
                    ["GROUP ID", "NAME", "MEMBERS"],
                    sorted.Select(g =>
                        new[]
                        {
                            g.GroupId.ToString(CultureInfo.InvariantCulture),
                            g.Name,
                            string.Join(
                                ",",
                                g.Members.Select(m => $"{m.Device.Ieee}/{m.EndpointId}")
                            ),
                        }
                    )
                )
        );

        return 0;
    }
}
