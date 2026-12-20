using System.CommandLine;
using System.Globalization;
using System.Text.Json.Serialization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using JetBrains.Annotations;
using Spectre.Console;

namespace Haus.Commands.State;

public sealed class StateListCommand(IAuthService auth, IHassClient client)
    : HausCommand<StateListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<StateListCommand, Settings>(
            services,
            "list",
            "List all entity states",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var states = await client.States.ListAsync<EntityState>(cancellationToken);
        var sorted = states.OrderBy(s => s.EntityId).ToList();

        OutputHelper.WriteResult(
            settings,
            states,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn(new TableColumn("Entity ID").NoWrap())
                    .AddColumn("State")
                    .AddColumn("Last Changed");

                foreach (var state in sorted)
                {
                    table.AddRow(
                        state.EntityId.EscapeMarkup(),
                        state.State.EscapeMarkup(),
                        state
                            .LastChanged.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
                            .EscapeMarkup()
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine($"[dim]{states.Count} entities[/]");
            },
            () =>
            {
                OutputHelper.WriteColumns(
                    ["ENTITY ID", "STATE", "LAST CHANGED"],
                    sorted.Select(s =>
                        new[]
                        {
                            s.EntityId,
                            s.State,
                            s.LastChanged.LocalDateTime.ToString("g", CultureInfo.CurrentCulture),
                        }
                    )
                );
            }
        );

        return 0;
    }
}

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
internal sealed record EntityState(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("attributes")] Dictionary<string, object?> Attributes,
    [property: JsonPropertyName("last_changed")] DateTimeOffset LastChanged,
    [property: JsonPropertyName("last_updated")] DateTimeOffset LastUpdated
);
