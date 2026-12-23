using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Label;

public sealed class LabelRemoveCommand(IAuthService auth, IHassClient client)
    : HausCommand<LabelRemoveCommand.Settings>(auth)
{
    private static readonly Argument<string> LabelIdArgument = new("label_id")
    {
        Description = "Label ID to remove (from `haus label list`)",
    };

    private static readonly Option<string[]> EntityOption = new("--entity")
    {
        Description = "Entity to unlabel (repeatable)",
        HelpName = "ENTITY_ID",
    };

    private static readonly Option<string[]> AreaOption = new("--area")
    {
        Description = "Area to unlabel (repeatable)",
        HelpName = "AREA_ID",
    };

    private static readonly Option<string[]> DeviceOption = new("--device")
    {
        Description = "Device to unlabel (repeatable)",
        HelpName = "DEVICE_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LabelRemoveCommand, Settings>(
            services,
            "remove",
            "Remove a label from entities, areas, and/or devices",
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
        // No label-existence check here: removing a stale/deleted label id from entries is valid cleanup.
        var (changed, total) = await LabelAssignment.ApplyAsync(
            client,
            settings.LabelId,
            settings.Entities,
            settings.Areas,
            settings.Devices,
            add: false,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "removed",
                label_id = settings.LabelId,
                changed,
                total,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Removed[/] [bold]{settings.LabelId.EscapeMarkup()}[/] from {changed} of {OutputHelper.Count(total, "target")} [dim]({total - changed} didn't have it)[/]"
                ),
            () => Console.WriteLine(settings.LabelId)
        );

        return 0;
    }
}
