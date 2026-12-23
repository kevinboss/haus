using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Device;

public abstract class DeviceStateCommand(
    IAuthService auth,
    IHassClient client,
    bool disabled,
    string pastTense,
    string color
) : HausCommand<DeviceStateCommand.Settings>(auth)
{
    private static readonly Argument<string> DeviceIdArgument = new("device_id")
    {
        Description = "Device ID (from `haus device list`)",
    };

    protected static Command Define<TCommand>(
        IServiceProvider services,
        string name,
        string description
    )
        where TCommand : DeviceStateCommand =>
        Cli.Define<TCommand, Settings>(
            services,
            name,
            description,
            result => new Settings { DeviceId = result.GetRequiredValue(DeviceIdArgument) },
            DeviceIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string DeviceId { get; init; }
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
            new(Disabled: disabled),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = pastTense.ToLowerInvariant(), id = settings.DeviceId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[{color}]{pastTense}[/] [bold]{settings.DeviceId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.DeviceId)
        );

        return 0;
    }
}

public sealed class DeviceEnableCommand(IAuthService auth, IHassClient client)
    : DeviceStateCommand(auth, client, disabled: false, "Enabled", "green")
{
    public static Command Define(IServiceProvider services) =>
        Define<DeviceEnableCommand>(services, "enable", "Re-enable a disabled device");
}

public sealed class DeviceDisableCommand(IAuthService auth, IHassClient client)
    : DeviceStateCommand(auth, client, disabled: true, "Disabled", "yellow")
{
    public static Command Define(IServiceProvider services) =>
        Define<DeviceDisableCommand>(services, "disable", "Disable a device (and its entities)");
}
