using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaPermitCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaPermitCommand.Settings>(auth)
{
    private const string DefaultDuration = "60s";
    private const int MaxDurationSeconds = 254;

    private static readonly Option<string> DurationOption = new("--duration")
    {
        DefaultValueFactory = _ => DefaultDuration,
        Description = "Duration to permit joining, e.g. 60s or 2m (0s to 254s, 0s closes joining)",
        HelpName = "DURATION",
    };

    private static readonly Option<string?> IeeeOption = new("--ieee")
    {
        Description = "Permit joining only through this router/coordinator IEEE address",
        HelpName = "IEEE",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaPermitCommand, Settings>(
            services,
            "permit",
            "Permit Zigbee devices to join the ZHA network (wraps zha.permit)",
            result => new Settings
            {
                Duration = result.GetValue(DurationOption) ?? DefaultDuration,
                Ieee = result.GetValue(IeeeOption),
            },
            DurationOption,
            IeeeOption
        );

    public sealed record Settings : HausSettings
    {
        public string Duration { get; init; } = DefaultDuration;

        public string? Ieee { get; init; }

        public int DurationSeconds => (int)DurationParser.Parse(Duration).TotalSeconds;

        public override string? Validate()
        {
            TimeSpan parsed;
            try
            {
                parsed = DurationParser.Parse(Duration);
            }
            catch (FormatException ex)
            {
                return ex.Message;
            }

            if (parsed.TotalSeconds < 0 || parsed.TotalSeconds > MaxDurationSeconds)
                return $"--duration must be between 0s and {MaxDurationSeconds}s.";

            if (Ieee is not null)
            {
                var (_, error) = ZhaMemberParser.NormalizeIeee(Ieee);
                if (error is not null)
                    return error;
            }
            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var durationSeconds = settings.DurationSeconds;
        var payload = new Dictionary<string, object?> { ["duration"] = durationSeconds };
        string? normalizedIeee = null;
        if (settings.Ieee is not null)
        {
            (normalizedIeee, _) = ZhaMemberParser.NormalizeIeee(settings.Ieee);
            payload["ieee"] = normalizedIeee;
        }

        await client.Services.CallAsync("zha", "permit", payload, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = durationSeconds == 0 ? "closed" : "permitted",
                duration = durationSeconds,
                ieee = normalizedIeee,
            },
            () =>
            {
                if (durationSeconds == 0)
                {
                    AnsiConsole.MarkupLine("[yellow]Closed[/] Zigbee joining.");
                    return;
                }

                var via = normalizedIeee is null
                    ? ""
                    : $" via [bold]{normalizedIeee.EscapeMarkup()}[/]";
                AnsiConsole.MarkupLine(
                    $"[green]Permitted[/] Zigbee joining for [bold]{durationSeconds}s[/]{via}."
                );
            },
            () => Console.WriteLine(durationSeconds)
        );

        return 0;
    }
}
