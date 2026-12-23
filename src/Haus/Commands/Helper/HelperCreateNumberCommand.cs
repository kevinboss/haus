using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;

namespace Haus.Commands.Helper;

public sealed class HelperCreateNumberCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperCreateNumberCommand.Settings>(auth)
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

    private static readonly Option<double> MinOption = new("--min")
    {
        CustomParser = Cli.RequiredNumber,
        Description = "Minimum value",
        HelpName = "N",
        Required = true,
    };

    private static readonly Option<double> MaxOption = new("--max")
    {
        CustomParser = Cli.RequiredNumber,
        Description = "Maximum value",
        HelpName = "N",
        Required = true,
    };

    private static readonly Option<double?> StepOption = new("--step")
    {
        CustomParser = Cli.Number,
        Description = "Step size",
        HelpName = "N",
    };

    private static readonly Option<double?> InitialOption = new("--initial")
    {
        CustomParser = Cli.Number,
        Description = "Initial value",
        HelpName = "N",
    };

    private static readonly Option<string?> ModeOption = Cli.OneOf(
        new Option<string?>("--mode") { Description = "Display mode" },
        "box",
        "slider"
    );

    private static readonly Option<string?> UnitOption = new("--unit")
    {
        Description = "Unit of measurement",
        HelpName = "UNIT",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperCreateNumberCommand, Settings>(
            services,
            "number",
            "Create an input_number",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                ObjectId = result.GetValue(ObjectIdOption),
                Icon = result.GetValue(IconOption),
                Min = result.GetRequiredValue(MinOption),
                Max = result.GetRequiredValue(MaxOption),
                Step = result.GetValue(StepOption),
                Initial = result.GetValue(InitialOption),
                Mode = result.GetValue(ModeOption),
                Unit = result.GetValue(UnitOption),
            },
            NameOption,
            ObjectIdOption,
            IconOption,
            MinOption,
            MaxOption,
            StepOption,
            InitialOption,
            ModeOption,
            UnitOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? ObjectId { get; init; }

        public string? Icon { get; init; }

        public required double Min { get; init; }

        public required double Max { get; init; }

        public double? Step { get; init; }

        public double? Initial { get; init; }

        public string? Mode { get; init; }

        public string? Unit { get; init; }

        public override string? Validate() =>
            HelperCreator.ValidateBase(Name, ObjectId)
            ?? (
                Max <= Min ? "--max must be greater than --min."
                : Initial < Min || Initial > Max ? "--initial must lie between --min and --max."
                : null
            );
    }

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?>
        {
            ["min"] = settings.Min,
            ["max"] = settings.Max,
        };
        if (settings.Step is not null)
            body["step"] = settings.Step.Value;
        if (settings.Initial is not null)
            body["initial"] = settings.Initial.Value;
        if (settings.Mode is not null)
            body["mode"] = settings.Mode;
        if (settings.Unit is not null)
            body["unit_of_measurement"] = settings.Unit;

        return HelperCreator.CreateAsync(
            client,
            HelperKind.Number,
            settings.Name,
            settings.ObjectId,
            settings.Icon,
            body,
            settings,
            cancellationToken
        );
    }
}
