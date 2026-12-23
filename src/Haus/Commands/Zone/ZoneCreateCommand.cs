using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zone;

public sealed class ZoneCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZoneCreateCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Zone display name",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<double?> LatOption = new("--lat")
    {
        CustomParser = Cli.Number,
        Description = "Zone latitude (-90 to 90)",
        HelpName = "LAT",
        Required = true,
    };

    private static readonly Option<double?> LngOption = new("--lng")
    {
        CustomParser = Cli.Number,
        Description = "Zone longitude (-180 to 180)",
        HelpName = "LNG",
        Required = true,
    };

    private static readonly Option<double?> RadiusOption = new("--radius")
    {
        CustomParser = Cli.Number,
        Description = "Zone radius in meters (default: 100)",
        HelpName = "METERS",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Zone icon (e.g. mdi:briefcase)",
        HelpName = "ICON",
    };

    private static readonly Option<bool> PassiveOption = new("--passive")
    {
        Description = "Mark zone as passive (won't trigger automations)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZoneCreateCommand, Settings>(
            services,
            "create",
            "Create a zone",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                Latitude = result.GetRequiredValue(LatOption)!.Value,
                Longitude = result.GetRequiredValue(LngOption)!.Value,
                Radius = result.GetValue(RadiusOption),
                Icon = result.GetValue(IconOption),
                Passive = result.GetValue(PassiveOption),
            },
            NameOption,
            LatOption,
            LngOption,
            RadiusOption,
            IconOption,
            PassiveOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public required double Latitude { get; init; }

        public required double Longitude { get; init; }

        public double? Radius { get; init; }

        public string? Icon { get; init; }

        public bool Passive { get; init; }

        public override string? Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
                return "--name cannot be empty.";
            if (Latitude is < -90 or > 90)
                return "--lat must be between -90 and 90.";
            if (Longitude is < -180 or > 180)
                return "--lng must be between -180 and 180.";
            if (Radius is <= 0)
                return "--radius must be positive.";
            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var id = await client.Zone.CreateAsync(
            new ZoneUpdate(
                Name: settings.Name,
                Latitude: settings.Latitude,
                Longitude: settings.Longitude,
                Radius: settings.Radius,
                Passive: settings.Passive ? true : null,
                Icon: settings.Icon
            ),
            cancellationToken
        );
        var entityId = $"{EntityKind.Zone.Domain}.{id}";

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "created",
                id,
                entity_id = entityId,
                name = settings.Name,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] [bold]{entityId.EscapeMarkup()}[/] ({settings.Name.EscapeMarkup()})"
                ),
            () => Console.WriteLine(entityId)
        );
        return 0;
    }
}
