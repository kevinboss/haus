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
        Description = "Set the user-facing name. Pass empty to revert to the integration's name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> AreaOption = new("--area")
    {
        Description = "Set area (e.g. living_room). Pass empty to clear",
        HelpName = "AREA_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DeviceUpdateCommand, Settings>(
            services,
            "update",
            "Update a device's registry fields (name, area)",
            result => new Settings
            {
                DeviceId = result.GetRequiredValue(DeviceIdArgument),
                Name = result.GetValue(NameOption),
                AreaId = result.GetValue(AreaOption),
            },
            DeviceIdArgument,
            NameOption,
            AreaOption
        );

    public sealed record Settings : HausSettings
    {
        public required string DeviceId { get; init; }

        public string? Name { get; init; }

        public string? AreaId { get; init; }

        public override string? Validate() =>
            Name is not null || AreaId is not null
                ? null
                : "No fields to update. Pass at least one option (--name, --area).";
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Device.GetAsync(settings.DeviceId, cancellationToken) is null)
        {
            OutputHelper.WriteError(
                settings,
                $"Device '{settings.DeviceId}' not found in registry."
            );
            return 1;
        }

        await client.Device.UpdateAsync(
            settings.DeviceId,
            new(NameByUser: settings.Name, AreaId: settings.AreaId),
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
