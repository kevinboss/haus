using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Area;

public sealed class AreaCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<AreaCreateCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Display name for the new area (e.g. 'Living Room')",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "MDI icon (e.g. mdi:sofa)",
        HelpName = "ICON",
    };

    private static readonly Option<string?> FloorOption = new("--floor")
    {
        Description = "Floor to place this area on (e.g. ground_floor)",
        HelpName = "FLOOR_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AreaCreateCommand, Settings>(
            services,
            "create",
            "Create a new area",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                Icon = result.GetValue(IconOption),
                FloorId = result.GetValue(FloorOption),
            },
            NameOption,
            IconOption,
            FloorOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? Icon { get; init; }

        public string? FloorId { get; init; }

        public override string? Validate() =>
            string.IsNullOrWhiteSpace(Name) ? "--name cannot be empty." : null;
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var created = await client.Area.CreateAsync(
            new NewArea(Name: settings.Name, Icon: settings.Icon, FloorId: settings.FloorId),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            created,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] [bold]{created.AreaId.EscapeMarkup()}[/] — \"{created.Name.EscapeMarkup()}\""
                ),
            () => Console.WriteLine(created.AreaId)
        );

        return 0;
    }
}
