using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateBooleanCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateBooleanCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Display name (HA derives the entity_id from this unless --object-id is set)",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<string?> ObjectIdOption = new("--object-id")
    {
        Description =
            "Object ID — becomes the entity name (e.g. bedtime_lock → input_boolean.bedtime_lock)",
        HelpName = "ID",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "MDI icon (e.g. mdi:lock)",
        HelpName = "ICON",
    };

    private static readonly Option<bool?> InitialOption = new("--initial")
    {
        Description = "Initial state",
        HelpName = "true|false",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateBooleanCommand, Settings>(
            services,
            "boolean",
            "Create an input_boolean",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Initial = result.GetValue(InitialOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            InitialOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public bool? Initial { get; init; }

        public override string? Validate() => HelperCreator.ValidateBase(Name, ObjectId);
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>();
        if (settings.Initial is not null)
            body["initial"] = settings.Initial.Value;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Boolean,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
