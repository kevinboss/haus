using System.CommandLine;
using System.Globalization;

namespace Haus.Commands;

public sealed record TimeWindow(string Since, string? Until)
{
    public const string DefaultSince = "1h";

    public static Option<string> SinceOption() =>
        new("--since", "-s")
        {
            Description = "How far back from --until to look (e.g. 30m, 1h, 2d)",
            HelpName = "DURATION",
            DefaultValueFactory = _ => DefaultSince,
        };

    public static Option<string?> UntilOption() =>
        new("--until", "-u")
        {
            Description = "End timestamp (ISO 8601). Default: now.",
            HelpName = "ISO_TIMESTAMP",
        };

    public string? Validate()
    {
        try
        {
            _ = DurationParser.Parse(Since);
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }

        return Until is not null && !TryParseUntil(Until, out _)
            ? "--until must be an ISO 8601 timestamp."
            : null;
    }

    public (DateTimeOffset Start, DateTimeOffset End) Resolve(DateTimeOffset now)
    {
        var end = Until is not null
            ? DateTimeOffset.Parse(
                Until,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            )
            : now;
        return (end - DurationParser.Parse(Since), end);
    }

    private static bool TryParseUntil(string until, out DateTimeOffset result) =>
        DateTimeOffset.TryParse(
            until,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out result
        );
}
