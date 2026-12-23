using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateCounterCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateCounterCommand.Settings>(auth)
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

    private static readonly Option<int?> InitialOption = new("--initial")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Initial value",
        HelpName = "N",
    };

    private static readonly Option<int?> MinOption = new("--min")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Minimum value",
        HelpName = "N",
    };

    private static readonly Option<int?> MaxOption = new("--max")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Maximum value",
        HelpName = "N",
    };

    private static readonly Option<int?> StepOption = new("--step")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Step size",
        HelpName = "N",
    };

    private static readonly Option<bool> RestoreOption = new("--restore")
    {
        Description = "Restore state across HA restarts",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateCounterCommand, Settings>(
            services,
            "counter",
            "Create a counter",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Initial = result.GetValue(InitialOption),
                Min = result.GetValue(MinOption),
                Max = result.GetValue(MaxOption),
                Step = result.GetValue(StepOption),
                Restore = result.GetValue(RestoreOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            InitialOption,
            MinOption,
            MaxOption,
            StepOption,
            RestoreOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public int? Initial { get; init; }

        public int? Min { get; init; }

        public int? Max { get; init; }

        public int? Step { get; init; }

        public bool Restore { get; init; }

        public override string? Validate() =>
            HelperCreator.ValidateBase(Name, ObjectId)
            ?? (
                Initial < Min || Initial > Max
                    ? "--initial must lie between --min and --max."
                    : null
            );
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>();
        if (settings.Initial is not null)
            body["initial"] = settings.Initial.Value;
        if (settings.Min is not null)
            body["minimum"] = settings.Min.Value;
        if (settings.Max is not null)
            body["maximum"] = settings.Max.Value;
        if (settings.Step is not null)
            body["step"] = settings.Step.Value;
        if (settings.Restore)
            body["restore"] = true;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Counter,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
