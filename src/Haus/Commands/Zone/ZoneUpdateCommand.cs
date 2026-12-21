using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zone;

public sealed class ZoneUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZoneUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> ZoneIdArgument = new("zone_id")
    {
        Description = "Zone entity ID (e.g. zone.home)",
    };

    private static readonly Option<double?> RadiusOption = new("--radius")
    {
        CustomParser = Cli.Number,
        Description = "Set the zone radius in meters",
        HelpName = "METERS",
    };

    private static readonly Option<double?> LatOption = new("--lat")
    {
        CustomParser = Cli.Number,
        Description = "Set the zone latitude (-90 to 90)",
        HelpName = "LAT",
    };

    private static readonly Option<double?> LngOption = new("--lng")
    {
        CustomParser = Cli.Number,
        Description = "Set the zone longitude (-180 to 180)",
        HelpName = "LNG",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Set the zone icon (e.g. mdi:home)",
        HelpName = "ICON",
    };

    private static readonly Option<bool> PassiveOption = new("--passive")
    {
        Description = "Mark zone as passive (won't trigger automations)",
    };

    private static readonly Option<bool> ActiveOption = new("--active")
    {
        Description = "Mark zone as active (default; cancels --passive)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full zone configuration as JSON (replaces all fields)",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZoneUpdateCommand, Settings>(
            services,
            "update",
            "Update a zone (radius, coordinates, icon, passive flag)",
            result => new Settings
            {
                ZoneId = result.GetRequiredValue(ZoneIdArgument),
                Radius = result.GetValue(RadiusOption),
                Latitude = result.GetValue(LatOption),
                Longitude = result.GetValue(LngOption),
                Icon = result.GetValue(IconOption),
                Passive = result.GetValue(PassiveOption),
                Active = result.GetValue(ActiveOption),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            ZoneIdArgument,
            RadiusOption,
            LatOption,
            LngOption,
            IconOption,
            PassiveOption,
            ActiveOption,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string ZoneId { get; init; }

        public double? Radius { get; init; }

        public double? Latitude { get; init; }

        public double? Longitude { get; init; }

        public string? Icon { get; init; }

        public bool Passive { get; init; }

        public bool Active { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public bool HasPartialField =>
            Radius is not null
            || Latitude is not null
            || Longitude is not null
            || Icon is not null
            || Passive
            || Active;

        public override string? Validate()
        {
            if (EntityKind.Zone.ValidateOptionalDomain(ZoneId) is { } notAZone)
                return notAZone;

            var jsonResult = JsonInput.ValidateOptional(Data, FromFile);
            if (jsonResult is not null)
                return jsonResult;

            var hasFullBody = Data is not null || FromFile is not null;
            if (hasFullBody && HasPartialField)
                return "--data/--from-file cannot be combined with partial flags (--radius, --lat, --lng, --icon, --passive, --active).";

            if (!hasFullBody && !HasPartialField)
                return "Provide at least one field to update (--radius, --lat, --lng, --icon, --passive/--active, --data, --from-file).";

            if (Passive && Active)
                return "Cannot pass both --passive and --active.";

            if (Radius is <= 0)
                return "--radius must be positive.";
            if (Latitude is < -90 or > 90)
                return "--lat must be between -90 and 90.";
            if (Longitude is < -180 or > 180)
                return "--lng must be between -180 and 180.";

            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = StripPrefix(settings.ZoneId);

        if (objectId == "home")
            return await UpdateHomeZoneAsync(settings, cancellationToken);

        var entityId = $"{EntityKind.Zone.Domain}.{objectId}";
        var current = await EntityKind.FindStateAsync<ZoneState>(
            client,
            entityId,
            cancellationToken
        );
        if (current is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Zone.NotFound(entityId));
            return 1;
        }

        var update = JsonInput.ReadAs<ZoneUpdate>(settings.Data, settings.FromFile)
            ?? Merge(settings, objectId, current);
        await client.Zone.UpdateAsync(objectId, update, cancellationToken);
        return WriteSuccess(settings);
    }

    private async Task<int> UpdateHomeZoneAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (
            settings.Icon is not null
            || settings.Passive
            || settings.Active
            || settings.Data is not null
            || settings.FromFile is not null
        )
        {
            OutputHelper.WriteError(
                settings,
                "zone.home is linked to HA's installation config — only --radius, --lat, --lng are supported."
            );
            return 1;
        }

        await client.Zone.UpdateCoreConfigAsync(
            latitude: settings.Latitude,
            longitude: settings.Longitude,
            radius: settings.Radius,
            cancellationToken: cancellationToken
        );
        return WriteSuccess(settings);
    }

    private static int WriteSuccess(Settings settings)
    {
        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = settings.ZoneId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.ZoneId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.ZoneId)
        );
        return 0;
    }

    private static ZoneUpdate Merge(Settings settings, string objectId, ZoneState current)
    {
        var a = current.Attributes;

        return new ZoneUpdate(
            Name: a.FriendlyName ?? objectId,
            Latitude: settings.Latitude ?? a.Latitude,
            Longitude: settings.Longitude ?? a.Longitude,
            Radius: settings.Radius ?? a.Radius,
            Icon: settings.Icon ?? a.Icon,
            Passive: settings.Passive || (!settings.Active && a.Passive)
        );
    }

    internal static string StripPrefix(string entityId) =>
        entityId.StartsWith("zone.", StringComparison.Ordinal) ? entityId[5..] : entityId;
}
