using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Helper;

internal static class HelperCreator
{
    public static string? ValidateBase(string name, string? objectId) =>
        string.IsNullOrWhiteSpace(name) ? "--name cannot be empty."
        : objectId is not null && string.IsNullOrWhiteSpace(objectId)
            ? "--object-id cannot be empty."
        : null;

    public static async Task<int> CreateAsync(
        IHassClient client,
        HelperKind kind,
        string name,
        string? objectId,
        string? icon,
        Dictionary<string, object?> bodyFields,
        IOutputSettings settings,
        CancellationToken cancellationToken
    )
    {
        var domain = kind.Domain();
        var fields = new Dictionary<string, object?>(bodyFields) { ["name"] = name };
        if (icon is not null)
            fields["icon"] = icon;

        var created = await client.Helper.CreateAsync(domain, fields, cancellationToken);
        var createdId = created.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        if (createdId is null)
        {
            OutputHelper.WriteError(
                settings,
                $"Created helper but no ID returned by HA. Response: {created}"
            );
            return 1;
        }

        var entry = await EntityRegistration.WaitAsync(
            client,
            domain,
            createdId,
            cancellationToken
        );
        if (entry is null)
        {
            OutputHelper.WriteError(settings, NotRegistered(domain, name, objectId));
            return 1;
        }

        var finalId = entry.EntityId;
        if (objectId is not null)
        {
            finalId = $"{domain}.{objectId}";
            await client.EntityRegistry.UpdateAsync(
                entry.EntityId,
                new(NewEntityId: finalId),
                cancellationToken
            );
        }

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "created",
                kind = kind.ToString().ToLowerInvariant(),
                entity_id = finalId,
            },
            () => AnsiConsole.MarkupLine($"[green]Created[/] [bold]{finalId.EscapeMarkup()}[/]"),
            () => Console.WriteLine(finalId)
        );

        return 0;
    }

    internal static string NotRegistered(string domain, string name, string? objectId) =>
        $"Created {domain} helper '{name}', but Home Assistant registered no entity for it "
        + (
            objectId is null
                ? "within five seconds."
                : "within five seconds, so --object-id was not applied."
        )
        + " Run `haus helper list` to find it.";
}
