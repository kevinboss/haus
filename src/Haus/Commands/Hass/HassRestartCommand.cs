using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Hass;

public sealed class HassRestartCommand(IAuthService auth, IHassClient client)
    : HausCommand<HassRestartCommand.Settings>(auth)
{
    private const string ValidResult = "valid";

    public sealed class Settings : HausSettings
    {
        [CommandOption("-w|--wait")]
        [Description(
            "Wait until Home Assistant is running again and no integration is still setting up"
        )]
        public bool Wait { get; init; }

        [CommandOption("-t|--timeout <DURATION>")]
        [Description("How long --wait waits (e.g. 90s, 5m). Default: 5m.")]
        public string Timeout { get; init; } = "5m";

        [CommandOption("-f|--force")]
        [Description("Restart even when the configuration check finds errors")]
        public bool Force { get; init; }

        public override ValidationResult Validate()
        {
            try
            {
                _ = DurationParser.Parse(Timeout);
            }
            catch (FormatException ex)
            {
                return ValidationResult.Error(ex.Message);
            }

            return ValidationResult.Success();
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (!settings.Force && !await ConfigIsValidAsync(settings, cancellationToken))
            return 1;

        await client.Core.RestartAsync(cancellationToken);

        if (!settings.Wait)
        {
            WriteRequested(settings);
            return 0;
        }

        var outcome = await new RestartWaiter(client).WaitAsync(
            DurationParser.Parse(settings.Timeout),
            cancellationToken
        );
        WriteOutcome(settings, outcome);
        return 0;
    }

    private async Task<bool> ConfigIsValidAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var check = await client.Config.CheckAsync(cancellationToken);
        if (string.Equals(check.Result, ValidResult, StringComparison.OrdinalIgnoreCase))
            return true;

        OutputHelper.WriteError(
            settings,
            $"The configuration is invalid, so Home Assistant was not restarted. "
                + $"Fix it or pass --force.{Environment.NewLine}{check.Errors}"
        );
        return false;
    }

    private static void WriteRequested(Settings settings) =>
        OutputHelper.WriteResult(
            settings,
            new { action = "restart" },
            () =>
                AnsiConsole.MarkupLine(
                    "[green]Restart requested.[/] Home Assistant will be unavailable for a moment."
                ),
            () => Console.WriteLine("restart")
        );

    private static void WriteOutcome(Settings settings, RestartOutcome outcome) =>
        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "restart",
                elapsed_seconds = Math.Round(outcome.Elapsed.TotalSeconds),
                failed_entries = outcome.FailedEntries,
            },
            () => WriteHumanOutcome(outcome),
            () =>
                OutputHelper.WriteColumns(
                    ["entry_id", "domain", "state", "title"],
                    outcome.FailedEntries.Select(e =>
                        new[] { e.EntryId, e.Domain, e.State ?? "", e.Title }
                    )
                )
        );

    private static void WriteHumanOutcome(RestartOutcome outcome)
    {
        AnsiConsole.MarkupLine(
            $"[green]Home Assistant is back[/] after {outcome.Elapsed.TotalSeconds:F0}s."
        );
        if (outcome.FailedEntries.Count == 0)
            return;

        AnsiConsole.MarkupLine(
            $"[yellow]{outcome.FailedEntries.Count} integration(s) did not load:[/]"
        );
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Domain")
            .AddColumn("Title")
            .AddColumn("State")
            .AddColumn("Entry ID");
        foreach (var e in outcome.FailedEntries)
            table.AddRow(
                e.Domain.EscapeMarkup(),
                e.Title.EscapeMarkup(),
                $"[red]{(e.State ?? "").EscapeMarkup()}[/]",
                e.EntryId.EscapeMarkup()
            );
        AnsiConsole.Write(table);
    }
}
