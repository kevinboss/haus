using System.CommandLine;
using System.Net;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Script;

public sealed class ScriptDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> ScriptIdArgument = new("script_id")
    {
        Description = "Script entity ID (e.g. script.notify_all_phones)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ScriptDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a script",
            result => new Settings { ScriptId = result.GetRequiredValue(ScriptIdArgument) },
            ScriptIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string ScriptId { get; init; }

        public override string? Validate() => EntityKind.Script.ValidateOptionalDomain(ScriptId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = ScriptGetCommand.StripPrefix(settings.ScriptId);
        try
        {
            await client.ScriptConfig.DeleteAsync(objectId, cancellationToken);
        }
        catch (HttpRequestException ex)
            when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            OutputHelper.WriteError(
                settings,
                await ScriptGetCommand.MissingConfigAsync(client, objectId, cancellationToken)
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", entity_id = settings.ScriptId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.ScriptId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.ScriptId)
        );

        return 0;
    }
}
