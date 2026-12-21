using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Scene;

public sealed class SceneUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<SceneUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> SceneIdArgument = new("scene_id")
    {
        Description = "Scene entity ID (e.g. scene.movies)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full scene configuration as JSON",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SceneUpdateCommand, Settings>(
            services,
            "update",
            "Update a config scene",
            result => new Settings
            {
                SceneId = result.GetRequiredValue(SceneIdArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            SceneIdArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string SceneId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() =>
            EntityKind.Scene.Validate(SceneId) ?? JsonInput.ValidateRequired(Data, FromFile);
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
                $"'{settings.SceneId}' is a runtime scene (created via scene.create service) and cannot be edited."
            );
            return 1;
        }

        var config = JsonInput.ReadAs<SceneConfig>(settings.Data, settings.FromFile)!;

        await client.SceneConfig.SaveAsync(state.Attributes.Id, config, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = settings.SceneId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.SceneId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.SceneId)
        );

        return 0;
    }
}
