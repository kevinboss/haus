using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Search;

public sealed class SearchRelatedCommand(IAuthService auth, IHassClient client)
    : HausCommand<SearchRelatedCommand.Settings>(auth)
{
    private static readonly string[] ItemTypes =
    [
        "area",
        "automation",
        "automation_blueprint",
        "config_entry",
        "device",
        "entity",
        "floor",
        "group",
        "integration",
        "label",
        "person",
        "scene",
        "script",
        "script_blueprint",
    ];

    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<item_id>")]
        [Description("ID of the item to search from (entity ID, device ID, area ID, ...)")]
        public required string ItemId { get; init; }

        [CommandOption("-t|--type <TYPE>")]
        [Description(
            "Item type of <item_id>: area, automation, config_entry, device, entity, floor, group, integration, label, person, scene, script, automation_blueprint, script_blueprint. Default: entity."
        )]
        public string Type { get; init; } = "entity";

        public override ValidationResult Validate() =>
            ItemTypes.Contains(Type)
                ? ValidationResult.Success()
                : ValidationResult.Error($"--type must be one of: {string.Join(", ", ItemTypes)}.");
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var related = await client.Search.RelatedAsync(
            settings.Type,
            settings.ItemId,
            cancellationToken
        );
        var rows = related
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .SelectMany(g =>
                g.Value.Order(StringComparer.Ordinal).Select(id => (Type: g.Key, Id: id))
            )
            .ToList();

        OutputHelper.WriteResult(
            settings,
            related,
            humanOutput: () => WriteHuman(rows, settings),
            porcelainOutput: () =>
                OutputHelper.WriteColumns(["TYPE", "ID"], rows.Select(r => new[] { r.Type, r.Id }))
        );

        return 0;
    }

    private static void WriteHuman(List<(string Type, string Id)> rows, Settings settings)
    {
        if (rows.Count == 0)
        {
            AnsiConsole.MarkupLine(
                $"[dim]Nothing related to {settings.Type.EscapeMarkup()} {settings.ItemId.EscapeMarkup()}.[/]"
            );
            return;
        }

        var table = new Table().Border(TableBorder.Rounded).AddColumn("Type").AddColumn("ID");
        foreach (var (type, id) in rows)
            table.AddRow($"[dim]{type.EscapeMarkup()}[/]", id.EscapeMarkup());

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{rows.Count} related item{(rows.Count == 1 ? "" : "s")}[/]");
    }
}
