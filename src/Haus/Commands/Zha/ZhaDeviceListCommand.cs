using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaDeviceListCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaDeviceListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaDeviceListCommand, Settings>(
            services,
            "list",
            "List ZHA Zigbee devices",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var devices = await client.Zha.ListDevicesAsync(cancellationToken);
        var sorted = devices
            .OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Ieee, StringComparer.OrdinalIgnoreCase)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            sorted,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn(new TableColumn("IEEE").NoWrap())
                    .AddColumn("Name")
                    .AddColumn("Manufacturer")
                    .AddColumn("Model")
                    .AddColumn("Type")
                    .AddColumn(new TableColumn("LQI").RightAligned())
                    .AddColumn("Status");

                foreach (var device in sorted)
                {
                    table.AddRow(
                        device.Ieee.EscapeMarkup(),
                        device.DisplayName.EscapeMarkup(),
                        (device.Manufacturer ?? "").EscapeMarkup(),
                        (device.Model ?? "").EscapeMarkup(),
                        (device.DeviceType ?? "").EscapeMarkup(),
                        device.Lqi?.ToString(CultureInfo.InvariantCulture) ?? "",
                        device.Available ? "[green]online[/]" : "[red]offline[/]"
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(sorted.Count, "device")}[/]");
            },
            () =>
                OutputHelper.WriteColumns(
                    ["IEEE", "NAME", "MANUFACTURER", "MODEL", "TYPE", "LQI", "AVAILABLE"],
                    sorted.Select(d =>
                        new[]
                        {
                            d.Ieee,
                            d.DisplayName,
                            d.Manufacturer ?? "",
                            d.Model ?? "",
                            d.DeviceType ?? "",
                            d.Lqi?.ToString(CultureInfo.InvariantCulture) ?? "",
                            d.Available ? "true" : "false",
                        }
                    )
                )
        );

        return 0;
    }
}
