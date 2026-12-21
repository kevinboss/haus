using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

[assembly: SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "Mirrors the haus event command, like the other command namespaces. Nothing outside this repository references it.",
    Scope = "namespace",
    Target = "~N:Haus.Commands.Event"
)]

namespace Haus.Commands.Event;

public sealed class EventListCommand(IAuthService auth, IHassClient client)
    : HausCommand<EventListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<EventListCommand, Settings>(
            services,
            "list",
            "List event types",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var events = await client.Events.ListTypesAsync(cancellationToken);

        OutputHelper.WriteResult(
            settings,
            events,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Event Type")
                    .AddColumn("Listener Count");

                foreach (var evt in events.OrderBy(e => e.Event))
                {
                    table.AddRow(
                        evt.Event.EscapeMarkup(),
                        evt.ListenerCount.ToString(CultureInfo.CurrentCulture)
                    );
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine($"[dim]{OutputHelper.Count(events.Count, "event type")}[/]");
            },
            () =>
            {
                OutputHelper.WriteColumns(
                    ["EVENT TYPE", "LISTENER COUNT"],
                    events
                        .OrderBy(e => e.Event)
                        .Select(e =>
                            new[]
                            {
                                e.Event,
                                e.ListenerCount.ToString(CultureInfo.InvariantCulture),
                            }
                        )
                );
            }
        );

        return 0;
    }
}
