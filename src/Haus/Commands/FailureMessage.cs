using Haus.HassClient;

namespace Haus.Commands;

/// <summary>Turns an exception from a running command into the error text the user sees.</summary>
public static class FailureMessage
{
    private const string SupervisorCommand = "supervisor/api";
    private const string MatterPrefix = "matter/";

    public static string For(Exception ex) =>
        ex is HassWebSocketException { Code: HassWebSocketException.UnknownCommandCode } ws
            ? UnknownCommand(ws.Command)
            : ex.Message;

    // Home Assistant registers these commands only when the part behind them is set up,
    // so "unknown command" means that part is missing rather than a typo in haus.
    private static string UnknownCommand(string? command) =>
        command switch
        {
            SupervisorCommand =>
                "This Home Assistant has no Supervisor. App commands need Home Assistant OS or a Supervised install.",
            not null when command.StartsWith(MatterPrefix, StringComparison.Ordinal) =>
                "The Matter integration isn't set up. Add it in Home Assistant first.",
            not null =>
                $"Home Assistant doesn't offer `{command}`. The integration it belongs to may not be set up.",
            null =>
                "Home Assistant doesn't offer this command. The integration it belongs to may not be set up.",
        };
}
