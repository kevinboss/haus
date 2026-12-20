using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Scene;

public sealed class SceneCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<SceneCreateCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandOption("--data <JSON>")]
        [Description("Full scene configuration as JSON (name, entities, optional icon)")]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read configuration JSON from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        [CommandOption("--config-id <ID>")]
        [Description("Config ID for the new scene (default: millisecond timestamp)")]
        public string? ConfigId { get; init; }

        public override ValidationResult Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var config = JsonInput.ReadAs<SceneConfig>(settings.Data, settings.FromFile)!;

        var configId = settings.ConfigId
            ?? DateTimeOffset
                .UtcNow.ToUnixTimeMilliseconds()
                .ToString(CultureInfo.InvariantCulture);

        if (await ConfigIdExists(configId, cancellationToken))
        {
            OutputHelper.WriteError(
                settings,
                $"Config ID '{configId}' is already in use. Pick a different --config-id."
            );
            return 1;
        }

        await client.SceneConfig.SaveAsync(configId, config, cancellationToken);

        var entry = await EntityKind.Scene.WaitForEntityAsync(client, configId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Scene.NotLoaded(configId));
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "created",
                id = configId,
                entity_id = entry.EntityId,
            },
            () =>
            {
                AnsiConsole.MarkupLine($"[green]Created[/] [bold]{configId.EscapeMarkup()}[/]");
                AnsiConsole.MarkupLine($"[dim]Entity:[/] [bold]{entry.EntityId.EscapeMarkup()}[/]");
            },
            () => Console.WriteLine($"{configId}\t{entry.EntityId}")
        );

        return 0;
    }

    private async Task<bool> ConfigIdExists(string configId, CancellationToken cancellationToken)
    {
        try
        {
            await client.SceneConfig.GetAsync<JsonElement>(configId, cancellationToken);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
