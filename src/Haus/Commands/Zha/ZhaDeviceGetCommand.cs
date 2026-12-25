using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaDeviceGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaDeviceGetCommand.Settings>(auth)
{
    private static readonly Argument<string> IeeeArgument = new("ieee")
    {
        Description = "Device IEEE address (from `haus zha device list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaDeviceGetCommand, Settings>(
            services,
            "get",
            "Show ZHA Zigbee device details",
            result => new Settings { Ieee = result.GetRequiredValue(IeeeArgument) },
            IeeeArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string Ieee { get; init; }

        public override string? Validate() => ZhaMemberParser.NormalizeIeee(Ieee).Error;
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var (ieee, _) = ZhaMemberParser.NormalizeIeee(settings.Ieee);
        var device = await client.Zha.GetDeviceAsync(ieee!, cancellationToken);
        if (device is null)
        {
            OutputHelper.WriteError(settings, $"ZHA device '{ieee}' not found.");
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            device,
            () => WriteHumanOutput(device),
            () => WritePorcelainOutput(device)
        );

        return 0;
    }

    private static void WriteHumanOutput(ZhaDevice device)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Property")
            .AddColumn("Value");

        table.AddRow("[bold]IEEE[/]", device.Ieee.EscapeMarkup());
        table.AddRow("[bold]Name[/]", device.DisplayName.EscapeMarkup());
        if (device.UserGivenName is not null && device.UserGivenName != device.Name)
            table.AddRow("[dim]Original Name[/]", device.Name.EscapeMarkup());
        table.AddRow("[bold]Status[/]", device.Available ? "[green]online[/]" : "[red]offline[/]");
        table.AddRow("[dim]NWK[/]", $"0x{device.Nwk:x4}");
        if (device.DeviceType is not null)
            table.AddRow("[dim]Type[/]", device.DeviceType.EscapeMarkup());
        if (device.Manufacturer is not null)
            table.AddRow("[dim]Manufacturer[/]", device.Manufacturer.EscapeMarkup());
        if (device.Model is not null)
            table.AddRow("[dim]Model[/]", device.Model.EscapeMarkup());
        if (device.PowerSource is not null)
            table.AddRow("[dim]Power Source[/]", device.PowerSource.EscapeMarkup());
        if (device.Lqi is not null)
            table.AddRow("[dim]LQI[/]", device.Lqi.Value.ToString(CultureInfo.InvariantCulture));
        if (device.Rssi is not null)
            table.AddRow("[dim]RSSI[/]", device.Rssi.Value.ToString(CultureInfo.InvariantCulture));
        if (device.AreaId is not null)
            table.AddRow("[dim]Area[/]", device.AreaId.EscapeMarkup());
        if (device.QuirkApplied && device.QuirkClass is not null)
            table.AddRow("[dim]Quirk[/]", device.QuirkClass.EscapeMarkup());
        if (device.Entities is { Count: > 0 })
            table.AddRow(
                "[dim]Entities[/]",
                string.Join(", ", device.Entities.Select(e => e.EntityId)).EscapeMarkup()
            );

        AnsiConsole.Write(table);
    }

    private static void WritePorcelainOutput(ZhaDevice device)
    {
        OutputHelper.WriteKeyValue("ieee", device.Ieee);
        OutputHelper.WriteKeyValue("name", device.DisplayName);
        OutputHelper.WriteKeyValue("original_name", device.Name);
        OutputHelper.WriteKeyValue("available", device.Available ? "true" : "false");
        OutputHelper.WriteKeyValue("nwk", $"0x{device.Nwk:x4}");
        OutputHelper.WriteKeyValue("device_type", device.DeviceType ?? "");
        OutputHelper.WriteKeyValue("manufacturer", device.Manufacturer ?? "");
        OutputHelper.WriteKeyValue("model", device.Model ?? "");
        OutputHelper.WriteKeyValue("power_source", device.PowerSource ?? "");
        OutputHelper.WriteKeyValue("lqi", device.Lqi?.ToString(CultureInfo.InvariantCulture) ?? "");
        OutputHelper.WriteKeyValue(
            "rssi",
            device.Rssi?.ToString(CultureInfo.InvariantCulture) ?? ""
        );
        OutputHelper.WriteKeyValue("area_id", device.AreaId ?? "");
        OutputHelper.WriteKeyValue("quirk_class", device.QuirkClass ?? "");
        OutputHelper.WriteKeyValue(
            "entities",
            device.Entities is null ? "" : string.Join(",", device.Entities.Select(e => e.EntityId))
        );
    }
}
