using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Scene;

public sealed class SceneActivateCommand(IAuthService auth, IHassClient client)
    : HausCommand<SceneActivateCommand.Settings>(auth)
{
    private static readonly Argument<string> SceneIdArgument = new("scene_id")
    {
        Description = "Scene entity ID (e.g. scene.movies)",
    };

    private static readonly Option<double?> TransitionOption = new("--transition")
    {
        CustomParser = Cli.Number,
        Description =
            "Transition duration in seconds (applies to compatible entities, e.g. lights)",
        HelpName = "SECONDS",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SceneActivateCommand, Settings>(
            services,
            "activate",
            "Activate a scene (wraps scene.turn_on)",
            result => new Settings
            {
                SceneId = result.GetRequiredValue(SceneIdArgument),
                Transition = result.GetValue(TransitionOption),
            },
            SceneIdArgument,
            TransitionOption
        );

    public sealed record Settings : HausSettings
    {
        public required string SceneId { get; init; }

        public double? Transition { get; init; }

        public override string? Validate() =>
            EntityKind.Scene.Validate(SceneId)
            ?? (Transition is < 0 ? "--transition must be non-negative." : null);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var payload = new Dictionary<string, object?> { ["entity_id"] = settings.SceneId };
        if (settings.Transition is not null)
            payload["transition"] = settings.Transition;

        if (!await EntityKind.ExistsAsync(client, settings.SceneId, cancellationToken))
        {
            OutputHelper.WriteError(settings, EntityKind.Scene.NotFound(settings.SceneId));
            return 1;
        }

        await client.Services.CallAsync("scene", "turn_on", payload, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "activated", entity_id = settings.SceneId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Activated[/] [bold]{settings.SceneId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.SceneId)
        );

        return 0;
    }
}
