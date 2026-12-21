using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class TimeWindowTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_default_window_is_the_last_hour()
    {
        var window = new TimeWindow(TimeWindow.DefaultSince, null);

        Assert.Null(window.Validate());
        Assert.Equal((Now.AddHours(-1), Now), window.Resolve(Now));
    }

    [Fact]
    public void Since_counts_back_from_until()
    {
        var window = new TimeWindow("30m", "2026-12-01T08:00:00");

        Assert.Null(window.Validate());
        var (start, end) = window.Resolve(Now);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 7, 30, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero), end);
    }

    [Fact]
    public void A_bad_duration_is_rejected()
    {
        Assert.Equal(
            "Duration '30' must end with s/m/h/d (e.g. 30m, 2h, 1d).",
            new TimeWindow("30", null).Validate()
        );
    }

    [Fact]
    public void A_bad_timestamp_is_rejected()
    {
        Assert.Equal(
            "--until must be an ISO 8601 timestamp.",
            new TimeWindow("1h", "yesterday").Validate()
        );
    }
}
