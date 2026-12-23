using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.Commands.Entity;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Helper;

public sealed class HelperGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperGetCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Helper entity ID (e.g. input_number.volume)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperGetCommand, Settings>(
            services,
            "get",
            "Show a helper's stored configuration",
            result => new Settings { EntityId = result.GetRequiredValue(EntityIdArgument) },
            EntityIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public override string? Validate() => HelperKinds.Validate(EntityId);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var domain = settings.EntityId.Split('.', 2)[0];
        var entry = await RegistryLookup.FindAsync(client, settings.EntityId, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, HelperKinds.NotFound(settings.EntityId));
            return 1;
        }

        var items = await client.Helper.ListAsync(domain, cancellationToken);
        var match = items.FirstOrDefault(item =>
            item.TryGetProperty("id", out var id) && id.GetString() == entry.UniqueId
        );
        if (match.ValueKind != JsonValueKind.Object)
        {
            OutputHelper.WriteError(
                settings,
                $"Helper '{settings.EntityId}' is not stored in UI helper config (it may be defined in YAML)."
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new { entity_id = settings.EntityId, config = match },
            () => WriteHuman(settings.EntityId, match),
            () => WritePorcelain(settings.EntityId, match)
        );
        return 0;
    }

    private static void WriteHuman(string entityId, JsonElement config)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Property")
            .AddColumn("Value");

        table.AddRow("[dim]Entity ID[/]", entityId.EscapeMarkup());
        if (
            config.TryGetProperty("id", out var storageId)
            && storageId.ValueKind == JsonValueKind.String
        )
            table.AddRow("[dim]Storage ID[/]", storageId.GetString()!.EscapeMarkup());
        foreach (var prop in config.EnumerateObject())
        {
            if (prop.Name == "id")
                continue;
            table.AddRow(
                $"[dim]{prop.Name.EscapeMarkup()}[/]",
                FormatValue(prop.Value).EscapeMarkup()
            );
        }

        AnsiConsole.Write(table);
    }

    private static void WritePorcelain(string entityId, JsonElement config)
    {
        OutputHelper.WriteKeyValue("entity_id", entityId);
        foreach (var prop in config.EnumerateObject())
            OutputHelper.WriteKeyValue(prop.Name, FormatValue(prop.Value));
    }

    private static string FormatValue(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.True => "yes",
            JsonValueKind.False => "no",
            JsonValueKind.Array => string.Join(
                ", ",
                value.EnumerateArray().Select(e => e.ToString())
            ),
            _ => value.ToString(),
        };
}
