using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Output;

public interface IOutputSettings
{
    bool Json { get; }
    bool Porcelain { get; }

    /// <summary>Show long table cells in full instead of cutting them to the console width.</summary>
    bool Wide => false;
}

public static class OutputHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new(HassJsonOptions.Default)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private const string ColumnsVariable = "COLUMNS";
    private const int UnlimitedWidth = short.MaxValue;

    private static IAnsiConsole StdErr =>
        AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(Console.Error) });

    /// <summary>
    /// Sizes output to <c>COLUMNS</c> when it is set. Output that goes to a pipe or a file
    /// otherwise stays 80 columns wide, or has no limit with <see cref="IOutputSettings.Wide"/>.
    /// Tables are cut to that width unless <see cref="IOutputSettings.Wide"/> is set.
    /// </summary>
    public static void ConfigureConsole(IOutputSettings settings)
    {
        if (
            int.TryParse(Environment.GetEnvironmentVariable(ColumnsVariable), out var columns)
            && columns > 0
        )
            AnsiConsole.Profile.Width = columns;
        else if (settings.Wide && Console.IsOutputRedirected)
            AnsiConsole.Profile.Width = UnlimitedWidth;

        if (!settings.Wide)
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

    /// <summary>Formats a time for porcelain output: ISO-8601 with its offset, the same in every locale.</summary>
    public static string Timestamp(DateTimeOffset time) =>
        time.ToString("o", CultureInfo.InvariantCulture);

    /// <summary>
    /// A count with its noun, such as "1 backup" or "3 backups". <paramref name="plural"/>
    /// defaults to <paramref name="singular"/> with an s.
    /// </summary>
    public static string Count(int count, string singular, string? plural = null) =>
        $"{count} {(count == 1 ? singular : plural ?? singular + "s")}";

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string FormatTimestamp(string? raw) =>
        !string.IsNullOrEmpty(raw)
        && DateTimeOffset.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var dt
        )
            ? FormatTimestamp(dt)
            : raw ?? "";

    public static void WriteError(IOutputSettings settings, Exception ex)
    {
        WriteError(settings, ex.Message);
    }

    public static void WriteError(IOutputSettings settings, string message) =>
        WriteError(settings.Json, message);

    public static void WriteError(bool json, string message)
    {
        if (json)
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
