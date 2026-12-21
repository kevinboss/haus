using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.State;

public sealed class StateGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<StateGetCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID (e.g. light.kitchen, vacuum.l40_ultra)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<StateGetCommand, Settings>(
            services,
            "get",
            "Get state and attributes of an entity",
            result => new Settings { EntityId = result.GetRequiredValue(EntityIdArgument) },
            EntityIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public override string? Validate() => EntityKind.ValidateEntityId(EntityId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var state = await EntityKind.FindStateAsync<EntityState>(
            client,
            settings.EntityId,
            cancellationToken
        );
        if (state is null)
        {
            OutputHelper.WriteError(settings, EntityKind.EntityNotFound(settings.EntityId));
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            state,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Property")
                    .AddColumn("Value");

                table.AddRow("[bold]Entity ID[/]", state.EntityId.EscapeMarkup());
                table.AddRow("[bold]State[/]", state.State.EscapeMarkup());
                table.AddRow(
                    "[bold]Last Changed[/]",
                    state
                        .LastChanged.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
                        .EscapeMarkup()
                );
                table.AddRow(
                    "[bold]Last Updated[/]",
                    state
                        .LastUpdated.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
                        .EscapeMarkup()
                );

                foreach (var (key, value) in state.Attributes.OrderBy(a => a.Key))
                {
                    var display = FormatAttributeValue(value);
                    table.AddRow($"[dim]{key.EscapeMarkup()}[/]", display.EscapeMarkup());
                }

                AnsiConsole.Write(table);
            },
            () =>
            {
                OutputHelper.WriteKeyValue("entity_id", state.EntityId);
                OutputHelper.WriteKeyValue("state", state.State);
                OutputHelper.WriteKeyValue(
                    "last_changed",
                    state.LastChanged.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
                );
                OutputHelper.WriteKeyValue(
                    "last_updated",
                    state.LastUpdated.LocalDateTime.ToString("g", CultureInfo.CurrentCulture)
                );

                foreach (var (key, value) in state.Attributes.OrderBy(a => a.Key))
                    OutputHelper.WriteKeyValue(key, FormatAttributeValue(value));
            }
        );

        return 0;
    }

    private static string FormatAttributeValue(object? value) =>
        value switch
        {
            JsonElement el => el.ToString(),
            null => "",
            _ => value.ToString() ?? "",
        };
}
