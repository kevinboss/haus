using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Script;

public sealed class ScriptUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> ScriptIdArgument = new("script_id")
    {
        Description = "Script entity ID (e.g. script.notify_all_phones)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full script configuration as JSON",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ScriptUpdateCommand, Settings>(
            services,
            "update",
            "Update a script's configuration",
            result => new Settings
            {
                ScriptId = result.GetRequiredValue(ScriptIdArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            ScriptIdArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string ScriptId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() =>
            EntityKind.Script.ValidateOptionalDomain(ScriptId)
            ?? JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = ScriptGetCommand.StripPrefix(settings.ScriptId);
        var config = JsonInput.ReadAs<ScriptConfig>(settings.Data, settings.FromFile)!;
        if (!await client.ScriptConfig.ExistsAsync(objectId, cancellationToken))
        {
            OutputHelper.WriteError(
                settings,
                await ScriptGetCommand.MissingConfigAsync(client, objectId, cancellationToken)
            );
            return 1;
        }

        await client.ScriptConfig.SaveAsync(objectId, config, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "updated", entity_id = settings.ScriptId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.ScriptId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.ScriptId)
        );

        return 0;
    }
}
