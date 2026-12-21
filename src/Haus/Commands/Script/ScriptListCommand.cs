using System.CommandLine;
using System.Globalization;
using Haus.Auth;
using Haus.Commands.State;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Script;

public sealed class ScriptListCommand(IAuthService auth, IHassClient client)
    : HausCommand<ScriptListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<ScriptListCommand, Settings>(
            services,
            "list",
            "List all scripts",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var states = await client.States.ListAsync<EntityState>(cancellationToken);
        var scripts = states
            .Where(s => s.EntityId.StartsWith("script.", StringComparison.Ordinal))
            .OrderBy(s => s.EntityId)
            .ToList();

        OutputHelper.WriteResult(
            settings,
            scripts,
            () => WriteHumanOutput(scripts),
            () =>
                OutputHelper.WriteColumns(
                    ["ENTITY ID", "ALIAS", "LAST TRIGGERED"],
                    scripts.Select(s =>
                        new[]
                        {
                            s.EntityId,
                            GetFriendlyName(s),
                            GetLastTriggered(s, OutputHelper.Timestamp),
                        }
                    )
                )
        );

        return 0;
    }

    private static void WriteHumanOutput(List<EntityState> scripts)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn(new TableColumn("Entity ID").NoWrap())
            .AddColumn("Alias")
            .AddColumn("Last Triggered");

        foreach (var s in scripts)
        {
            table.AddRow(
                s.EntityId.EscapeMarkup(),
                GetFriendlyName(s).EscapeMarkup(),
                GetLastTriggered(s, FormatLocal).EscapeMarkup()
            );
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(scripts.Count, "script")}[/]");
    }

    private static string GetFriendlyName(EntityState s) =>
        s.Attributes.TryGetValue("friendly_name", out var name) && name is not null
            ? name.ToString() ?? ""
            : "";

    private static string FormatLocal(DateTimeOffset time) =>
        time.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);

    private static string GetLastTriggered(EntityState s, Func<DateTimeOffset, string> format)
    {
        if (!s.Attributes.TryGetValue("last_triggered", out var lt) || lt is null)
            return "never";

        var text = lt.ToString();
        if (string.IsNullOrEmpty(text))
            return "never";

        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var dt
        )
            ? format(dt)
            : text;
    }
}
