using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Haus.IntegrationTests;

/// <summary>One run of the <c>haus</c> build under test, as a separate process.</summary>
public sealed partial record HausRun(int ExitCode, string Out, string Err)
{
    private static readonly string HausDll = Path.Combine(AppContext.BaseDirectory, "haus.dll");

    /// <summary>
    /// Stdout and stderr with every run of whitespace turned into one space, so a check
    /// on a message doesn't depend on where the console wrapped it.
    /// </summary>
    public string Text => Whitespace().Replace($"{Out} {Err}", " ").Trim();

    public JsonElement Json => JsonElement.Parse(Out);

    public string[] Lines => Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The header of a <c>--porcelain</c> table.</summary>
    public string Header => Lines[0];

    /// <summary>The <c>error</c> of a <c>--json</c> run, which haus writes to stderr.</summary>
    public string? JsonError => JsonElement.Parse(Err).GetProperty("error").GetString();

    public static async Task<HausRun> StartAsync(
        IReadOnlyList<string> args,
        string url,
        string token,
        string xdgConfigHome
    )
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment =
            {
                ["HASS_URL"] = url,
                ["HASS_TOKEN"] = token,
                ["XDG_CONFIG_HOME"] = xdgConfigHome,
            },
        };
        start.ArgumentList.Add(HausDll);
        foreach (var arg in args)
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new HausRun(process.ExitCode, await stdout, await stderr);
    }

    public override string ToString() => $"exit {ExitCode}\nstdout:\n{Out}\nstderr:\n{Err}";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
