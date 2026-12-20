using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Helper;

public sealed class HelperCreateTimerCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateTimerCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandOption("--name <NAME>", isRequired: true)]
        [Description("Display name")]
        public required string Name { get; init; }

        [CommandOption("--object-id <ID>")]
        [Description("Object ID — becomes the entity name")]
        public string? ObjectId { get; init; }

        [CommandOption("--icon <ICON>")]
        [Description("MDI icon")]
        public string? Icon { get; init; }

        [CommandOption("--duration <DUR>", isRequired: true)]
        [Description("Timer duration (e.g. 30s, 5m, 1h)")]
        public required string Duration { get; init; }

        [CommandOption("--restore")]
        [Description("Restore running state across HA restarts")]
        public bool Restore { get; init; }

        public override ValidationResult Validate()
        {
            TimeSpan duration;
            try
            {
                duration = DurationParser.Parse(Duration);
            }
            catch (FormatException ex)
            {
                return ValidationResult.Error(ex.Message);
            }

            return duration.TotalSeconds > int.MaxValue
                ? ValidationResult.Error($"Duration '{Duration}' is too long for a timer.")
                : ValidationResult.Success();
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
