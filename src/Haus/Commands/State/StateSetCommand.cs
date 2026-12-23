using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.State;

public sealed class StateSetCommand(IAuthService auth, IHassClient client)
    : HausCommand<StateSetCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Entity ID (e.g. sensor.custom_value)",
    };

    private static readonly Argument<string> StateArgument = new("state")
    {
        Description = "State value to set",
    };

    private static readonly Option<string?> AttributesOption = new("--attributes")
    {
        Description = "Entity attributes as JSON",
        HelpName = "JSON",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<StateSetCommand, Settings>(
            services,
            "set",
            "Set state of an entity",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                State = result.GetRequiredValue(StateArgument),
                Attributes = result.GetValue(AttributesOption),
            },
            EntityIdArgument,
            StateArgument,
            AttributesOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public required string State { get; init; }

        public string? Attributes { get; init; }

        public override string? Validate() =>
            EntityKind.ValidateEntityId(EntityId)
            ?? JsonInput.ValidateObject(Attributes, "--attributes");
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var payload = new Dictionary<string, object> { ["state"] = settings.State };

        if (settings.Attributes is not null)
        {
            var attrs = JsonSerializer.Deserialize<Dictionary<string, object>>(settings.Attributes);
            if (attrs is not null)
                payload["attributes"] = attrs;
        }

        var result = await client.States.SetAsync<EntityState>(
            settings.EntityId,
            payload,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            result,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Set[/] [bold]{settings.EntityId.EscapeMarkup()}[/] to [bold]{result.State.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine($"{settings.EntityId}\t{result.State}")
        );

        return 0;
    }
}
