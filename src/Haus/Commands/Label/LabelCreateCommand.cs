using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Label;

public sealed class LabelCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<LabelCreateCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Display name for the new label (e.g. 'Critical')",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<string?> ColorOption = new("--color")
    {
        Description = "Color name (e.g. red, blue, primary)",
        HelpName = "COLOR",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "MDI icon (e.g. mdi:alert)",
        HelpName = "ICON",
    };

    private static readonly Option<string?> DescriptionOption = new("--description")
    {
        Description = "Optional description",
        HelpName = "TEXT",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LabelCreateCommand, Settings>(
            services,
            "create",
            "Create a new label",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                Color = result.GetValue(ColorOption),
                Icon = result.GetValue(IconOption),
                Description = result.GetValue(DescriptionOption),
            },
            NameOption,
            ColorOption,
            IconOption,
            DescriptionOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string? Color { get; init; }

        public string? Icon { get; init; }

        public string? Description { get; init; }

        public override string? Validate() =>
            string.IsNullOrWhiteSpace(Name) ? "--name cannot be empty." : null;
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var created = await client.Label.CreateAsync(
            new NewLabel(
                Name: settings.Name,
                Color: settings.Color,
                Icon: settings.Icon,
                Description: settings.Description
            ),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            created,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] [bold]{created.LabelId.EscapeMarkup()}[/] — \"{created.Name.EscapeMarkup()}\""
                ),
            () => Console.WriteLine(created.LabelId)
        );

        return 0;
    }
}
