using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateDatetimeCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateDatetimeCommand.Settings>(auth)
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

    private static readonly Option<bool> HasDateOption = new("--has-date")
    {
        Description = "Include a date component",
    };

    private static readonly Option<bool> HasTimeOption = new("--has-time")
    {
        Description = "Include a time component",
    };

    private static readonly Option<string?> InitialOption = new("--initial")
    {
        Description = "Initial value (ISO timestamp, e.g. 2026-05-19T08:00:00)",
        HelpName = "ISO",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateDatetimeCommand, Settings>(
            services,
            "datetime",
            "Create an input_datetime",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                HasDate = result.GetValue(HasDateOption),
                HasTime = result.GetValue(HasTimeOption),
                Initial = result.GetValue(InitialOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            HasDateOption,
            HasTimeOption,
            InitialOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public bool HasDate { get; init; }

        public bool HasTime { get; init; }

        public string? Initial { get; init; }

        public override string? Validate() =>
            HelperCreator.ValidateBase(Name, ObjectId)
            ?? (HasDate || HasTime ? null : "Pass --has-date and/or --has-time.");
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>
        {
            ["has_date"] = settings.HasDate,
            ["has_time"] = settings.HasTime,
        };
        if (settings.Initial is not null)
            body["initial"] = settings.Initial;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Datetime,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
