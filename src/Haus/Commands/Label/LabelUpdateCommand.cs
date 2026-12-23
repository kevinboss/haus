using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Label;

public sealed class LabelUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<LabelUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> LabelIdArgument = new("label_id")
    {
        Description = "Label ID to update (e.g. critical)",
    };

    private static readonly Option<string?> NameOption = new("--name")
    {
        Description = "Set display name",
        HelpName = "NAME",
    };

    private static readonly Option<string?> ColorOption = new("--color")
    {
        Description = "Set color. Pass empty to clear",
        HelpName = "COLOR",
    };

    private static readonly Option<string?> IconOption = new("--icon")
    {
        Description = "Set icon (e.g. mdi:alert). Pass empty to clear",
        HelpName = "ICON",
    };

    private static readonly Option<string?> DescriptionOption = new("--description")
    {
        Description = "Set description. Pass empty to clear",
        HelpName = "TEXT",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LabelUpdateCommand, Settings>(
            services,
            "update",
            "Update a label (name, color, icon, description)",
            result => new Settings
            {
                LabelId = result.GetRequiredValue(LabelIdArgument),
                Name = result.GetValue(NameOption),
                Color = result.GetValue(ColorOption),
                Icon = result.GetValue(IconOption),
                Description = result.GetValue(DescriptionOption),
            },
            LabelIdArgument,
            NameOption,
            ColorOption,
            IconOption,
            DescriptionOption
        );

    public sealed record Settings : HausSettings
    {
        public required string LabelId { get; init; }

        public string? Name { get; init; }

        public string? Color { get; init; }

        public string? Icon { get; init; }

        public string? Description { get; init; }

        public override string? Validate()
        {
            var hasAnyChange =
                Name is not null
                || Color is not null
                || Icon is not null
                || Description is not null;
            return hasAnyChange
                ? null
                : "No fields to update. Pass at least one option (--name, --color, --icon, --description).";
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Label.GetAsync(settings.LabelId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, $"Label '{settings.LabelId}' not found in registry.");
            return 1;
        }

        await client.Label.UpdateAsync(
            settings.LabelId,
            new(
                Name: settings.Name,
                Color: settings.Color,
                Icon: settings.Icon,
                Description: settings.Description
            ),
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", id = settings.LabelId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.LabelId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.LabelId)
        );

        return 0;
    }
}
