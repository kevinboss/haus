using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Label;

public sealed class LabelAssignCommand(IAuthService auth, IHassClient client)
    : HausCommand<LabelAssignCommand.Settings>(auth)
{
    private static readonly Argument<string> LabelIdArgument = new("label_id")
    {
        Description = "Label ID to assign (from `haus label list`)",
    };

    private static readonly Option<string[]> EntityOption = new("--entity")
    {
        Description = "Entity to label (repeatable)",
        HelpName = "ENTITY_ID",
    };

    private static readonly Option<string[]> AreaOption = new("--area")
    {
        Description = "Area to label (repeatable)",
        HelpName = "AREA_ID",
    };

    private static readonly Option<string[]> DeviceOption = new("--device")
    {
        Description = "Device to label (repeatable)",
        HelpName = "DEVICE_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LabelAssignCommand, Settings>(
            services,
            "assign",
            "Assign a label to entities, areas, and/or devices",
            result => new Settings
            {
                LabelId = result.GetRequiredValue(LabelIdArgument),
                Entities = result.GetValue(EntityOption) ?? [],
                Areas = result.GetValue(AreaOption) ?? [],
                Devices = result.GetValue(DeviceOption) ?? [],
            },
            LabelIdArgument,
            EntityOption,
            AreaOption,
            DeviceOption
        );

    public sealed record Settings : HausSettings
    {
        public required string LabelId { get; init; }

        public string[] Entities { get; init; } = [];

        public string[] Areas { get; init; } = [];

        public string[] Devices { get; init; } = [];

        public override string? Validate()
        {
            if (Entities.Length + Areas.Length + Devices.Length == 0)
                return "Pass at least one target: --entity, --area, and/or --device.";
            foreach (var entityId in Entities)
            {
                if (EntityKind.ValidateEntityId(entityId) is { } entityError)
                    return entityError;
            }
            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var label = await client.Label.GetAsync(settings.LabelId, cancellationToken);
        if (label is null)
        {
            OutputHelper.WriteError(
                settings,
                $"Label '{settings.LabelId}' not found. Create it first with `haus label create`."
            );
            return 1;
        }

        var (changed, total) = await LabelAssignment.ApplyAsync(
            client,
            settings.LabelId,
            settings.Entities,
            settings.Areas,
            settings.Devices,
            add: true,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "assigned",
                label_id = settings.LabelId,
                changed,
                total,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Assigned[/] [bold]{settings.LabelId.EscapeMarkup()}[/] to {changed} of {OutputHelper.Count(total, "target")} [dim]({total - changed} already had it)[/]"
                ),
            () => Console.WriteLine(settings.LabelId)
        );

        return 0;
    }
}
