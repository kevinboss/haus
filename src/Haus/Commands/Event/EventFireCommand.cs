using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Event;

public sealed class EventFireCommand(IAuthService auth, IHassClient client)
    : HausCommand<EventFireCommand.Settings>(auth)
{
    private static readonly Argument<string> EventTypeArgument = new("event_type")
    {
        Description = "Event type to fire",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Event data as JSON",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read event data JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<EventFireCommand, Settings>(
            services,
            "fire",
            "Fire a custom event",
            result => new Settings
            {
                EventType = result.GetRequiredValue(EventTypeArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            EventTypeArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EventType { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() =>
            string.IsNullOrWhiteSpace(EventType)
                ? "Event type cannot be empty."
                : JsonInput.ValidateOptional(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var data = JsonInput.ReadAs<Dictionary<string, object>>(settings.Data, settings.FromFile);

        var result = await client.Events.FireAsync(settings.EventType, data, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "fired",
                event_type = settings.EventType,
                result,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Fired[/] [bold]{settings.EventType.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EventType)
        );

        return 0;
    }
}
