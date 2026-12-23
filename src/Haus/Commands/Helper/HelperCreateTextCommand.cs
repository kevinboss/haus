using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateTextCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateTextCommand.Settings>(auth)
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

    private static readonly Option<string?> InitialOption = new("--initial")
    {
        Description = "Initial value",
        HelpName = "VALUE",
    };

    private static readonly Option<int?> MinOption = new("--min")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Minimum length",
        HelpName = "LENGTH",
    };

    private static readonly Option<int?> MaxOption = new("--max")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Maximum length",
        HelpName = "LENGTH",
    };

    private static readonly Option<string?> ModeOption = Cli.OneOf(
        new Option<string?>("--mode") { Description = "Display mode" },
        "text",
        "password"
    );

    private static readonly Option<string?> PatternOption = new("--pattern")
    {
        Description = "Regex pattern the value must match",
        HelpName = "REGEX",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateTextCommand, Settings>(
            services,
            "text",
            "Create an input_text",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Initial = result.GetValue(InitialOption),
                Min = result.GetValue(MinOption),
                Max = result.GetValue(MaxOption),
                Mode = result.GetValue(ModeOption),
                Pattern = result.GetValue(PatternOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            InitialOption,
            MinOption,
            MaxOption,
            ModeOption,
            PatternOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public string? Initial { get; init; }

        public int? Min { get; init; }

        public int? Max { get; init; }

        public string? Mode { get; init; }

        public string? Pattern { get; init; }

        public override string? Validate() => HelperCreator.ValidateBase(Name, ObjectId);
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>();
        if (settings.Initial is not null)
            body["initial"] = settings.Initial;
        if (settings.Min is not null)
            body["min"] = settings.Min.Value;
        if (settings.Max is not null)
            body["max"] = settings.Max.Value;
        if (settings.Mode is not null)
            body["mode"] = settings.Mode;
        if (settings.Pattern is not null)
            body["pattern"] = settings.Pattern;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Text,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
