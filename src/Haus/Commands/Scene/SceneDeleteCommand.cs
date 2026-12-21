using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Scene;

public sealed class SceneDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<SceneDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> SceneIdArgument = new("scene_id")
    {
        Description = "Scene entity ID (e.g. scene.movies)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SceneDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a config scene",
            result => new Settings { SceneId = result.GetRequiredValue(SceneIdArgument) },
            SceneIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string SceneId { get; init; }

        public override string? Validate() => EntityKind.Scene.Validate(SceneId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var state = await EntityKind.FindStateAsync<SceneState>(
            client,
            settings.SceneId,
            cancellationToken
        );
        if (state is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Scene.NotFound(settings.SceneId));
            return 1;
        }
        if (state.Attributes.Id is null)
        {
            OutputHelper.WriteError(
                settings,
                $"'{settings.SceneId}' is a runtime scene (created via scene.create service) and is not deletable via this command. It disappears on HA restart."
            );
            return 1;
        }

        await client.SceneConfig.DeleteAsync(state.Attributes.Id, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = settings.SceneId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.SceneId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.SceneId)
        );

        return 0;
    }
}
