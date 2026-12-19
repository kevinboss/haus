using System.Text.Json;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Output;

public interface IOutputSettings
{
    bool Json { get; }
    bool Porcelain { get; }
}

public static class OutputHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new(HassJsonOptions.Default)
    {
        WriteIndented = true,
    };
    private const string ColumnsVariable = "COLUMNS";
    private const int UnlimitedWidth = short.MaxValue;

    private static IAnsiConsole StdErr =>
        AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) });

    /// <summary>
    /// Sizes output to <c>COLUMNS</c> when it is set. Output that goes to a pipe or a file
    /// otherwise stays 80 columns wide, or has no limit with <paramref name="wide"/>.
    /// Tables are cut to that width unless <paramref name="wide"/> is set.
    /// </summary>
    public static void ConfigureConsole(bool wide)
    {
        if (
            int.TryParse(Environment.GetEnvironmentVariable(ColumnsVariable), out var columns)
            && columns > 0
        )
            AnsiConsole.Profile.Width = columns;
        else if (wide && Console.IsOutputRedirected)
            AnsiConsole.Profile.Width = UnlimitedWidth;

        if (!wide)
            AnsiConsole.Console.Pipeline.Attach(new TableFitter());
    }

    public static void WriteResult<T>(
        IOutputSettings settings,
        T data,
        Action humanOutput,
        Action porcelainOutput
    )
    {
        if (settings.Json)
            Console.WriteLine(JsonSerializer.Serialize(data, JsonOptions));
        else if (settings.Porcelain)
            porcelainOutput();
        else
            humanOutput();
    }

    public static void WriteColumns(string[] headers, IEnumerable<string[]> rows)
    {
        var allRows = rows.ToList();
        Console.WriteLine(string.Join('\t', headers));
        foreach (var row in allRows)
            Console.WriteLine(string.Join('\t', row));
    }

    public static void WriteKeyValue(string key, string value)
    {
        Console.WriteLine($"{key}\t{value}");
    }

    public static void WriteError(IOutputSettings settings, Exception ex)
    {
        WriteError(settings, ex.Message);
    }

    public static void WriteError(IOutputSettings settings, string message)
    {
        if (settings.Json)
            Console.Error.WriteLine(JsonSerializer.Serialize(new { error = message }, JsonOptions));
        else
            StdErr.MarkupLine($"[red]Error:[/] {message.EscapeMarkup()}");
    }

    public static void WriteWarning(IOutputSettings settings, string message)
    {
        if (settings.Json)
            Console.Error.WriteLine(
                JsonSerializer.Serialize(new { warning = message }, JsonOptions)
            );
        else
            StdErr.MarkupLine($"[yellow]Warning:[/] {message.EscapeMarkup()}");
    }
}
