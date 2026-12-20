using System.CommandLine;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Automation;

public sealed class AutomationCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<AutomationCreateCommand.Settings>(auth)
{
    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full automation configuration as JSON (alias, triggers, actions, ...)",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read configuration JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    private static readonly Option<string?> ConfigIdOption = new("--config-id")
    {
        Description = "Config ID for the new automation (default: millisecond timestamp)",
        HelpName = "ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AutomationCreateCommand, Settings>(
            services,
            "create",
            "Create a new automation from a JSON configuration",
            result => new Settings
            {
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
                ConfigId = result.GetValue(ConfigIdOption),
            },
            DataOption,
            FromFileOption,
            ConfigIdOption
        );

    public sealed record Settings : HausSettings
    {
        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public string? ConfigId { get; init; }

        public override string? Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var config = JsonInput.ReadAs<AutomationConfig>(settings.Data, settings.FromFile)!;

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

        await client.AutomationConfig.SaveAsync(configId, config, cancellationToken);

        var entry = await EntityKind.Automation.WaitForEntityAsync(
            client,
            configId,
            cancellationToken
        );
        if (entry is null)
        {
            OutputHelper.WriteError(settings, EntityKind.Automation.NotLoaded(configId));
            return 1;
        }

        var entityId = settings.ConfigId is null
            ? entry.EntityId
            : await AlignEntityIdAsync(entry.EntityId, configId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "created",
                id = configId,
                entity_id = entityId,
            },
            () =>
            {
                AnsiConsole.MarkupLine($"[green]Created[/] [bold]{configId.EscapeMarkup()}[/]");
                AnsiConsole.MarkupLine($"[dim]Entity:[/] [bold]{entityId.EscapeMarkup()}[/]");
            },
            () => Console.WriteLine($"{configId}\t{entityId}")
        );

        return 0;
    }

    private async Task<string> AlignEntityIdAsync(
        string entityId,
        string configId,
        CancellationToken cancellationToken
    )
    {
        var desiredEntityId = $"{EntityKind.Automation.Domain}.{configId}";
        if (entityId != desiredEntityId)
            await client.EntityRegistry.UpdateAsync(
                entityId,
                new(NewEntityId: desiredEntityId),
                cancellationToken
            );
        return desiredEntityId;
    }

    private async Task<bool> ConfigIdExists(string configId, CancellationToken cancellationToken)
    {
        try
        {
            await client.AutomationConfig.GetAsync<JsonElement>(configId, cancellationToken);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
