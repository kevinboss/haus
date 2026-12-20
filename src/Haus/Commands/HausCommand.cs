using System.CommandLine;
using Haus.Auth;
using Haus.Output;
using JetBrains.Annotations;
using Spectre.Console;

namespace Haus.Commands;

/// <summary>
/// The output options every command takes. They are recursive options of the root command,
/// so a command accepts them without declaring them.
/// </summary>
public static class OutputOptions
{
    public static readonly Option<bool> Json = new("--json")
    {
        Description = "Output as JSON",
        Recursive = true,
    };

    public static readonly Option<bool> Porcelain = new("--porcelain")
    {
        Description = "Plain text output for scripting",
        Recursive = true,
    };

    public static readonly Option<bool> Wide = new("--wide")
    {
        Description = "Show long table cells in full instead of cutting them to the terminal width",
        Recursive = true,
    };
}

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors | ImplicitUseTargetFlags.Members)]
public abstract record HausSettings : IOutputSettings
{
    public bool Json { get; init; }

    public bool Porcelain { get; init; }

    public bool Wide { get; init; }

    /// <summary>The error that keeps these settings from running, or null if there is none.</summary>
    public virtual string? Validate() => null;

    internal HausSettings WithOutput(ParseResult result) =>
        this with
        {
            Json = result.GetValue(OutputOptions.Json),
            Porcelain = result.GetValue(OutputOptions.Porcelain),
            Wide = result.GetValue(OutputOptions.Wide),
        };
}

/// <summary>A command that runs with settings bound from the command line.</summary>
public abstract class CliCommand<TSettings>
    where TSettings : HausSettings
{
    public abstract Task<int> ExecuteAsync(TSettings settings, CancellationToken cancellationToken);
}

/// <summary>A command that talks to Home Assistant and so needs a login.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
public abstract class HausCommand<TSettings>(IAuthService auth) : CliCommand<TSettings>
    where TSettings : HausSettings
{
    public override async Task<int> ExecuteAsync(
        TSettings settings,
        CancellationToken cancellationToken
    )
    {
        if (!auth.IsLoggedIn)
        {
            OutputHelper.WriteError(
                settings,
                "Not logged in. Run `haus login` or set HASS_URL/HASS_TOKEN."
            );
            return 1;
        }

        OutputHelper.ConfigureConsole(settings);
        if (
            settings.Json
            || settings.Porcelain
            || !AnsiConsole.Profile.Capabilities.Interactive
            || !ShowsSpinner(settings)
        )
            return await RunAsync(settings, cancellationToken);

        var exitCode = 0;
        await AnsiConsole
            .Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync("Running...", async _ =>
            {
                exitCode = await RunAsync(settings, cancellationToken);
            });
        return exitCode;
    }

    protected abstract Task<int> RunAsync(TSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the command runs behind a spinner in an interactive terminal. A command that
    /// prompts returns false, because Spectre.Console cannot prompt while a spinner runs.
    /// </summary>
    protected virtual bool ShowsSpinner(TSettings settings) => true;
}
