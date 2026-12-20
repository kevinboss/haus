using System.CommandLine;
using System.Text.RegularExpressions;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Search;

public sealed partial class SearchRelatedCommand(IAuthService auth, IHassClient client)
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

    private static readonly Argument<string> ItemIdArgument = new("item_id")
    {
        Description = "ID of the item to search from (entity ID, device ID, area ID, ...)",
    };

    private static readonly Option<string?> TypeOption = new("--type", "-t")
    {
        Description =
            "Item type of <item_id>: area, automation, config_entry, device, entity, floor, group, integration, label, person, scene, script, automation_blueprint, script_blueprint. Default: detected from the ID's shape (entity ID, config entry ID or device ID). An automation, group, person, scene or script entity ID is searched as that type, which finds what it references. Use -t entity to find what references it.",
        HelpName = "TYPE",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SearchRelatedCommand, Settings>(
            services,
            "related",
            "List automations, scripts, devices, areas and other items related to an item",
            result => new Settings
            {
                ItemId = result.GetRequiredValue(ItemIdArgument),
                Type = result.GetValue(TypeOption),
            },
            ItemIdArgument,
            TypeOption
        );

    public sealed record Settings : HausSettings
    {
        public required string ItemId { get; init; }

        public string? Type { get; init; }

        public override string? Validate() =>
            Type is null || ItemTypes.Contains(Type)
                ? null
                : $"--type must be one of: {string.Join(", ", ItemTypes)}.";
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var type = settings.Type ?? DetectType(settings.ItemId);
        if (type is null)
        {
            OutputHelper.WriteError(
                settings,
                $"Can't tell what kind of item '{settings.ItemId}' is. "
                    + $"Pass --type ({string.Join(", ", ItemTypes)})."
            );
            return 1;
        }

        var related = await SearchAsync(settings, type, cancellationToken);
        if (related is null)
            return 1;

        var rows = related
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .SelectMany(g =>
                g.Value.Order(StringComparer.Ordinal).Select(id => (Type: g.Key, Id: id))
            )
            .ToList();

        OutputHelper.WriteResult(
            settings,
            related,
            humanOutput: () => WriteHuman(rows, type, settings.ItemId),
            porcelainOutput: () =>
                OutputHelper.WriteColumns(["TYPE", "ID"], rows.Select(r => new[] { r.Type, r.Id }))
        );

        return 0;
    }

    // Home Assistant searches these entities as their own item type, which finds what they
    // reference. As an entity, the search finds what references them instead.
    private static readonly string[] EntityItemTypes =
    [
        "automation",
        "group",
        "person",
        "scene",
        "script",
    ];

    internal static string? DetectType(string itemId) =>
        itemId switch
        {
            _ when EntityId().IsMatch(itemId) => EntityItemTypes.FirstOrDefault(t =>
                itemId.StartsWith($"{t}.", StringComparison.Ordinal)
            ) ?? "entity",
            _ when Ulid().IsMatch(itemId) => "config_entry",
            _ when DeviceId().IsMatch(itemId) => "device",
            _ => null,
        };

    [GeneratedRegex(@"^[a-z0-9_]+\.[a-z0-9_]+$")]
    private static partial Regex EntityId();

    [GeneratedRegex("^[0-9A-HJKMNP-TV-Z]{26}$")]
    private static partial Regex Ulid();

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex DeviceId();

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> SearchAsync(
        Settings settings,
        string type,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await client.Search.RelatedAsync(type, settings.ItemId, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            OutputHelper.WriteError(
                settings,
                $"Searching from {type} '{settings.ItemId}' failed: {ex.Message}. "
                    + "Check that the ID is of that type, or pass --type."
            );
            return null;
        }
    }

    private static void WriteHuman(List<(string Type, string Id)> rows, string type, string itemId)
    {
        if (rows.Count == 0)
        {
            AnsiConsole.MarkupLine(
                $"[dim]Nothing related to {type.EscapeMarkup()} {itemId.EscapeMarkup()}.[/]"
            );
            return;
        }

        var table = new Table().Border(TableBorder.Rounded).AddColumn("Type").AddColumn("ID");
        foreach (var (relatedType, id) in rows)
            table.AddRow($"[dim]{relatedType.EscapeMarkup()}[/]", id.EscapeMarkup());

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{rows.Count} related item{(rows.Count == 1 ? "" : "s")}[/]");
    }
}
