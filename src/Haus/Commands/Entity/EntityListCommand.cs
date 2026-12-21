using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Entity;

public sealed class EntityListCommand(IAuthService auth, IHassClient client)
    : HausCommand<EntityListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<EntityListCommand, Settings>(
            services,
            "list",
            "List all registered entities (including disabled/hidden)",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var entries = await client.EntityRegistry.ListAsync(cancellationToken);
        var sorted = entries.OrderBy(e => e.EntityId).ToList();

        OutputHelper.WriteResult(
            settings,
            sorted,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn(new TableColumn("Entity ID").NoWrap())
                    .AddColumn("Name")
                    .AddColumn("Platform")
                    .AddColumn("Area")
                    .AddColumn("Status");

                foreach (var entry in sorted)
                {
                    table.AddRow(
                        entry.EntityId.EscapeMarkup(),
                        entry.DisplayName.EscapeMarkup(),
                        (entry.Platform ?? "").EscapeMarkup(),
                        (entry.AreaId ?? "").EscapeMarkup(),
                        entry.Status switch
                        {
                            "disabled" => "[red]disabled[/]",
                            "hidden" => "[yellow]hidden[/]",
                            _ => "[green]active[/]",
                        }
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine(
                    $"[dim]{OutputHelper.Count(sorted.Count, "entity", "entities")}[/]"
                );
            },
            () =>
                OutputHelper.WriteColumns(
                    ["ENTITY ID", "NAME", "PLATFORM", "AREA", "STATUS"],
                    sorted.Select(e =>
                        new[]
                        {
                            e.EntityId,
                            e.DisplayName,
                            e.Platform ?? "",
                            e.AreaId ?? "",
                            e.Status,
                        }
                    )
                )
        );

        return 0;
    }
}
