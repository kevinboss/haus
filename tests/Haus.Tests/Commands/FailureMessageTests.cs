using Haus.Commands;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class FailureMessageTests
{
    [Theory]
    [InlineData(
        "supervisor/api",
        "This Home Assistant has no Supervisor. App commands need Home Assistant OS or a Supervised install."
    )]
    [InlineData(
        "matter/commission",
        "The Matter integration isn't set up. Add it in Home Assistant first."
    )]
    [InlineData(
        "recorder/list_statistic_ids",
        "Home Assistant doesn't offer `recorder/list_statistic_ids`. The integration it belongs to may not be set up."
    )]
    public void An_unknown_command_names_what_is_missing(string command, string expected)
    {
        var ex = new HassWebSocketException(
            HassWebSocketException.UnknownCommandCode,
            "Unknown command.",
            command
        );

        Assert.Equal(expected, FailureMessage.For(ex));
    }

    [Fact]
    public void Other_errors_keep_their_message()
    {
        var ex = new HassWebSocketException(
            HassWebSocketException.TimeoutCode,
            "timed out",
            "supervisor/api"
        );

        Assert.Equal("timed out", FailureMessage.For(ex));
    }
}
