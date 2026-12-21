using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Hass;

public sealed class HassStopCommand(IAuthService auth, IHassClient client)
    : HausCommand<HassStopCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<HassStopCommand, Settings>(
            services,
            "stop",
            "Stop Home Assistant (homeassistant.stop)",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        await client.Core.StopAsync(cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "stop_requested" },
            () =>
                AnsiConsole.MarkupLine(
                    "[green]Stopping[/] Home Assistant… (a supervisor/OS install will restart it)"
                ),
            () => Console.WriteLine("stop")
        );

        return 0;
    }
}
