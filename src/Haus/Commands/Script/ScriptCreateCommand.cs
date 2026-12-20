using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Script;

public sealed class ScriptCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptCreateCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandOption("--data <JSON>")]
        [Description(
            "Full script configuration as JSON (alias, sequence, optional mode/fields/description)"
        )]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read configuration JSON from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        [CommandOption("--object-id <ID>", isRequired: true)]
        [Description(
            "Script object ID — becomes the entity name (e.g. notify_all_phones → script.notify_all_phones)"
        )]
        public required string ObjectId { get; init; }

        public override ValidationResult Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = ScriptGetCommand.StripPrefix(settings.ObjectId);
        var config = JsonInput.ReadAs<ScriptConfig>(settings.Data, settings.FromFile)!;

        await client.ScriptConfig.SaveAsync(objectId, config, cancellationToken);

        var entry = await EntityKind.Script.WaitForEntityAsync(client, objectId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Script.NotLoaded(objectId));
            return 1;
        }

        var entityId = entry.EntityId;
        OutputHelper.WriteResult(
            settings,
            new { action = "created", id = entityId },
            () => AnsiConsole.MarkupLine($"[green]Created[/] [bold]{entityId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(entityId)
        );

        return 0;
    }
}
