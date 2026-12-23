using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Script;

public sealed class ScriptCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptCreateCommand.Settings>(auth)
{
    private static readonly Option<string?> DataOption = new("--data")
    {
        Description =
            "Full script configuration as JSON (alias, sequence, optional mode/fields/description)",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    private static readonly Option<string> ObjectIdOption = new("--object-id")
    {
        Description =
            "Script object ID — becomes the entity name (e.g. notify_all_phones → script.notify_all_phones)",
        HelpName = "ID",
        Required = true,
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ScriptCreateCommand, Settings>(
            services,
            "create",
            "Create a new script from a JSON configuration",
            result => new Settings
            {
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
                ObjectId = result.GetRequiredValue(ObjectIdOption),
            },
            DataOption,
            FromFileOption,
            ObjectIdOption
        );

    public sealed record Settings : HausSettings
    {
        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public required string ObjectId { get; init; }

        public override string? Validate() =>
            string.IsNullOrWhiteSpace(ObjectId)
                ? "--object-id cannot be empty."
                : JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var objectId = ScriptGetCommand.StripPrefix(settings.ObjectId);
        var config = JsonInput.ReadAs<ScriptConfig>(settings.Data, settings.FromFile)!;

        if (await client.ScriptConfig.ExistsAsync(objectId, cancellationToken))
        {
            OutputHelper.WriteError(
                settings,
                $"Object ID '{objectId}' is already in use. Pick a different --object-id."
            );
            return 1;
        }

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
            new { action = "created", entity_id = entityId },
            () => AnsiConsole.MarkupLine($"[green]Created[/] [bold]{entityId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(entityId)
        );

        return 0;
    }
}
