using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Device;

public sealed class DeviceUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<DeviceUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> DeviceIdArgument = new("device_id")
    {
        Description = "Device ID to update (from `haus device list`)",
    };

    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Set the user-facing name; pass empty to revert to the integration's name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> AreaOption = new("--area")
    {
        Description = "Set area (e.g. living_room); pass empty to clear",
        HelpName = "AREA_ID",
    };

    private static readonly Option<bool> DisableOption = new("--disable")
    {
        Description = "Disable the device (and its entities)",
    };

    private static readonly Option<bool> EnableOption = new("--enable")
    {
        Description = "Re-enable the device",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DeviceUpdateCommand, Settings>(
            services,
            "update",
            "Update a device (name, area, disable/enable)",
            result => new Settings
            {
                DeviceId = result.GetRequiredValue(DeviceIdArgument),
                Name = result.GetValue(NameOption),
                AreaId = result.GetValue(AreaOption),
                Disable = result.GetValue(DisableOption),
                Enable = result.GetValue(EnableOption),
            },
            DeviceIdArgument,
            NameOption,
            AreaOption,
            DisableOption,
            EnableOption
        );

    public sealed record Settings : HausSettings
    {
        public required string DeviceId { get; init; }

        public string? Name { get; init; }

        public string? AreaId { get; init; }

        public bool Disable { get; init; }

        public bool Enable { get; init; }

        public override string? Validate()
        {
            if (Disable && Enable)
                return "Cannot pass both --disable and --enable.";

            var hasAnyChange = Name is not null || AreaId is not null || Disable || Enable;
            return hasAnyChange
                ? null
                : "No fields to update. Pass at least one option (--name, --area, --disable, --enable).";
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        bool? disabled =
            settings.Disable ? true
            : settings.Enable ? false
            : null;

        await client.Device.UpdateAsync(
            settings.DeviceId,
            new(NameByUser: settings.Name, AreaId: settings.AreaId, Disabled: disabled),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", id = settings.DeviceId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.DeviceId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.DeviceId)
        );

        return 0;
    }
}
