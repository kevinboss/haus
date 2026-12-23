using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateTimerCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateTimerCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Display name",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<string?> ObjectIdOption = new("--object-id")
    {
        Description = "Object ID — becomes the entity name",
        HelpName = "ID",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "MDI icon",
        HelpName = "ICON",
    };

    private static readonly Option<string> DurationOption = new("--duration")
    {
        Description = "Timer duration (e.g. 30s, 5m, 1h)",
        HelpName = "DUR",
        Required = true,
    };

    private static readonly Option<bool> RestoreOption = new("--restore")
    {
        Description = "Restore running state across HA restarts",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateTimerCommand, Settings>(
            services,
            "timer",
            "Create a timer",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Duration = result.GetRequiredValue(DurationOption),
                Restore = result.GetValue(RestoreOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            DurationOption,
            RestoreOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public required string Duration { get; init; }

        public bool Restore { get; init; }

        public override string? Validate()
        {
            if (HelperCreator.ValidateBase(Name, ObjectId) is { } baseError)
                return baseError;
            TimeSpan duration;
            try
            {
                duration = DurationParser.Parse(Duration);
            }
            catch (FormatException ex)
            {
                return ex.Message;
            }

            return duration.TotalSeconds > int.MaxValue
                ? $"Duration '{Duration}' is too long for a timer."
                : null;
        }
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>
        {
            ["duration"] = (int)DurationParser.Parse(settings.Duration).TotalSeconds,
        };
        if (settings.Restore)
            body["restore"] = true;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Timer,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
