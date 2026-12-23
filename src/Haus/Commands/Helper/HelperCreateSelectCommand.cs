using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateSelectCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateSelectCommand.Settings>(auth)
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

    private static readonly Option<string> OptionsOption = new("--options")
    {
        Description = "Comma-separated list of options",
        HelpName = "CSV",
        Required = true,
    };

    private static readonly Option<string?> InitialOption = new("--initial")
    {
        Description = "Initial option (must be one of --options)",
        HelpName = "VALUE",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateSelectCommand, Settings>(
            services,
            "select",
            "Create an input_select",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Options = result.GetRequiredValue(OptionsOption),
                Initial = result.GetValue(InitialOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            OptionsOption,
            InitialOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public required string Options { get; init; }

        public string? Initial { get; init; }

        public override string? Validate() => HelperCreator.ValidateBase(Name, ObjectId);
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var options = settings.Options.Split(
            ',',
            StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries
        );
        var body = new Dictionary<string, object?> { ["options"] = options };
        if (settings.Initial is not null)
            body["initial"] = settings.Initial;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Select,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
