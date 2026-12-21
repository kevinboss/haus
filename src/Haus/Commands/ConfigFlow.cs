using System.Text.Json;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands;

// Shared rendering for data-entry flows (config-entry reauth/reconfigure, repair fixes). A step is either a
// form asking for input, an external (browser/OAuth) step, or a terminal result. Reauth and
// reconfigure flows signal success with an `abort` whose reason ends in "_successful".
internal static class ConfigFlow
{
    public static bool IsSuccess(OptionsFlowStep step) =>
        step.Type == "create_entry"
        || (
            step is { Type: "abort", Reason: { } r }
            && r.EndsWith("_successful", StringComparison.Ordinal)
        );

    public static bool IsConfirmation(OptionsFlowStep step)
    {
        if (step.Type != "form")
            return false;
        return step.DataSchema is not { ValueKind: JsonValueKind.Array } fields
            || fields.GetArrayLength() == 0;
    }

    // Human-readable view of what a not-yet-submitted step needs.
    public static void WriteInspectBody(OptionsFlowStep step, string submitHint)
    {
        switch (step.Type)
        {
            case "form":
                WriteFormSchema(step);
                WriteHint(
                    submitHint.Replace(
                        "{...}",
                        FlowForm.DataExample(FlowForm.Parse(step.DataSchema))
                    )
                );
                break;
            case "external_step":
                AnsiConsole.MarkupLine(
                    "[yellow]Browser-based (OAuth) step[/] — open this URL to complete, then re-run:"
                );
                AnsiConsole.WriteLine(step.Url ?? "(no URL provided)");
                break;
            case "menu":
                WriteMenuOptions(step);
                WriteHint(submitHint.Replace("{...}", "{\"next_step_id\": \"<option>\"}"));
                break;
            default:
                AnsiConsole.MarkupLine($"[dim]Step type: {step.Type.EscapeMarkup()}[/]");
                break;
        }
    }

    public static void WritePorcelainInspect(OptionsFlowStep step)
    {
        OutputHelper.WriteKeyValue("step_id", step.StepId ?? "");
        OutputHelper.WriteKeyValue("type", step.Type);
        Console.WriteLine();
        if (step.Type == "external_step")
        {
            OutputHelper.WriteKeyValue("url", step.Url ?? "");
            return;
        }
        if (step.Type == "menu")
        {
            var options = MenuOptions(step).ToList();
            if (options.Any(o => o.Label.Length > 0))
                OutputHelper.WriteColumns(
                    ["OPTION", "LABEL"],
                    options.Select(o => new[] { o.Id, o.Label })
                );
            else
                OutputHelper.WriteColumns(["OPTION"], options.Select(o => new[] { o.Id }));
            return;
        }
        WritePorcelainSchema(step);
    }

    public static IEnumerable<(string Id, string Label)> MenuOptions(OptionsFlowStep step) =>
        step.MenuOptions switch
        {
            { ValueKind: JsonValueKind.Array } a => a.EnumerateArray()
                .Select(o => (o.GetString() ?? "", "")),
            { ValueKind: JsonValueKind.Object } o => o.EnumerateObject()
                .Select(p => (p.Name, p.Value.GetString() ?? "")),
            _ => [],
        };

    private static void WriteMenuOptions(OptionsFlowStep step)
    {
        var options = MenuOptions(step).ToList();
        if (options.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]This flow presents a menu, but offered no options.[/]");
            return;
        }

        var labelled = options.Any(o => o.Label.Length > 0);
        var table = new Table().Border(TableBorder.Rounded).AddColumn("Option");
        if (labelled)
            table.AddColumn("Label");

        foreach (var (id, label) in options)
        {
            if (labelled)
                table.AddRow(id.EscapeMarkup(), label.EscapeMarkup());
            else
                table.AddRow(id.EscapeMarkup());
        }
        AnsiConsole.Write(table);
    }

    private static void WriteHint(string hint) => Console.WriteLine(hint);

    // Result of submitting input to a flow. Returns the process exit code.
    public static int WriteResult(
        IOutputSettings settings,
        OptionsFlowStep result,
        string entryId,
        string verb
    )
    {
        if (IsSuccess(result))
        {
            OutputHelper.WriteResult(
                settings,
                result,
                () => AnsiConsole.MarkupLine($"[green]{verb}[/] [bold]{entryId.EscapeMarkup()}[/]"),
                () => Console.WriteLine(entryId)
            );
            return 0;
        }

        return result.Type switch
        {
            "form" => Fail(settings, FormMessage(result)),
            "external_step" => Fail(
                settings,
                "This integration uses a browser-based (OAuth) step that can't be completed from the CLI. "
                    + $"Open this URL to finish, then re-run:\n{result.Url ?? "(no URL provided)"}"
            ),
            "abort" => Fail(settings, $"Flow ended: {result.Reason ?? "unknown reason"}"),
            _ => Fail(settings, $"Unexpected flow result type: {result.Type}"),
        };
    }

    private static string FormMessage(OptionsFlowStep result) =>
        result.Errors is { ValueKind: JsonValueKind.Object } e && e.EnumerateObject().Any()
            ? $"Submission rejected: {e}"
            : "The flow needs more input (multi-step); run the same command without --data to see the next fields.";

    public static void WriteFormSchema(OptionsFlowStep step)
    {
        var fields = FlowForm.Parse(step.DataSchema);
        if (fields.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]This step takes no fields.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Field")
            .AddColumn("Type")
            .AddColumn("Default")
            .AddColumn("Required");
        foreach (var field in fields)
        {
            if (!field.IsSection)
            {
                AddFieldRow(table, field.Name, field);
                continue;
            }
            table.AddRow(field.Name.EscapeMarkup(), "section", "", "");
            foreach (var inner in field.Fields)
                AddFieldRow(table, $"  {inner.Name}", inner);
        }
        AnsiConsole.Write(table);
    }

    private static void AddFieldRow(Table table, string name, FlowField field) =>
        table.AddRow(
            name.EscapeMarkup(),
            field.Type.EscapeMarkup(),
            FlowForm.Display(field).EscapeMarkup(),
            field.Required ? "[yellow]yes[/]" : "[dim]no[/]"
        );

    public static void WritePorcelainSchema(OptionsFlowStep step) =>
        OutputHelper.WriteColumns(
            ["FIELD", "TYPE", "DEFAULT", "REQUIRED"],
            FlowForm
                .Flatten(FlowForm.Parse(step.DataSchema))
                .Select(f =>
                    new[]
                    {
                        f.Name,
                        f.Field.Type,
                        FlowForm.Display(f.Field),
                        f.Field.Required ? "yes" : "no",
                    }
                )
        );

    /// <summary>The step with the current values of secret fields masked, for JSON output.</summary>
    public static OptionsFlowStep Masked(OptionsFlowStep step) =>
        step with
        {
            DataSchema = FlowForm.MaskSecrets(step.DataSchema),
        };

    private static int Fail(IOutputSettings settings, string message)
    {
        OutputHelper.WriteError(settings, message);
        return 1;
    }
}
