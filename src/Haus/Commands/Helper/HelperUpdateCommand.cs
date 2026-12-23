using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.Commands.Entity;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Helper;

public sealed class HelperUpdateCommand(IAuthService auth, IHassClient client)
    : HausCommand<HelperUpdateCommand.Settings>(auth)
{
    private static readonly Argument<string> EntityIdArgument = new("entity_id")
    {
        Description = "Helper entity ID (e.g. input_number.volume)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Helper fields to update as JSON (e.g. '{\"max\": 200}')",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read helper update JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HelperUpdateCommand, Settings>(
            services,
            "update",
            "Update a helper's stored configuration",
            result => new Settings
            {
                EntityId = result.GetRequiredValue(EntityIdArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            EntityIdArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string EntityId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() =>
            HelperKinds.Validate(EntityId) ?? JsonInput.ValidateRequired(Data, FromFile);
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

        var patch = ReadFields(settings);
        if (patch.Count == 0)
        {
            OutputHelper.WriteError(
                settings,
                "No fields to update. Pass a non-empty JSON object with --data or --from-file."
            );
            return 1;
        }

        var items = await client.Helper.ListAsync(domain, cancellationToken);
        var existing = items.FirstOrDefault(i =>
            i.TryGetProperty("id", out var idProp)
            && idProp.ValueKind == JsonValueKind.String
            && idProp.GetString() == entry.UniqueId
        );
        if (existing.ValueKind != JsonValueKind.Object)
        {
            OutputHelper.WriteError(
                settings,
                $"Helper '{settings.EntityId}' is not managed through UI storage and cannot be updated."
            );
            return 1;
        }

        var fields = Merge(existing, patch);
        var updated = await client.Helper.UpdateAsync(
            domain,
            entry.UniqueId,
            fields,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "updated",
                entity_id = settings.EntityId,
                config = updated,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Updated[/] [bold]{settings.EntityId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.EntityId)
        );
        return 0;
    }

    private static Dictionary<string, object?> Merge(
        JsonElement existing,
        Dictionary<string, object?> patch
    )
    {
        var merged = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in existing.EnumerateObject())
        {
            if (prop.Name != "id")
                merged[prop.Name] = prop.Value.Clone();
        }
        foreach (var (key, value) in patch)
            merged[key] = value;
        return merged;
    }

    private static Dictionary<string, object?> ReadFields(Settings settings)
    {
        var element = JsonInput.Read(settings.Data, settings.FromFile)!.Value;
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in element.EnumerateObject())
            fields[prop.Name] = prop.Value.Clone();
        return fields;
    }
}
