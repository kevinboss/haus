using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Area;

public sealed class AreaUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<AreaUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> AreaIdArgument = new("area_id")
    {
        Description = "Area ID to update (e.g. living_room)",
    };

    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Set display name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Set icon (e.g. mdi:sofa). Pass empty to clear",
        HelpName = "ICON",
    };

    private static readonly Option<string?> FloorOption = new("--floor")
    {
        Description = "Set floor (e.g. ground_floor). Pass empty to clear",
        HelpName = "FLOOR_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AreaUpdateCommand, Settings>(
            services,
            "update",
            "Update an area (name, icon, floor)",
            result => new Settings
            {
                AreaId = result.GetRequiredValue(AreaIdArgument),
                Name = result.GetValue(NameOption),
                Icon = result.GetValue(IconOption),
                FloorId = result.GetValue(FloorOption),
            },
            AreaIdArgument,
            NameOption,
            IconOption,
            FloorOption
        );

    public sealed record Settings : HausSettings
    {
        public required string AreaId { get; init; }

        public string? Name { get; init; }

        public string? Icon { get; init; }

        public string? FloorId { get; init; }

        public override string? Validate()
        {
            var hasAnyChange = Name is not null || Icon is not null || FloorId is not null;
            return hasAnyChange
                ? null
                : "No fields to update. Pass at least one option (--name, --icon, --floor).";
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Area.GetAsync(settings.AreaId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, $"Area '{settings.AreaId}' not found in registry.");
            return 1;
        }

        await client.Area.UpdateAsync(
            settings.AreaId,
            new(Name: settings.Name, Icon: settings.Icon, FloorId: settings.FloorId),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", id = settings.AreaId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.AreaId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.AreaId)
        );

        return 0;
    }
}
