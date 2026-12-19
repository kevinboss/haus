using System.ComponentModel;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using JetBrains.Annotations;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands;

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors | ImplicitUseTargetFlags.Members)]
public abstract class HausSettings : CommandSettings, IOutputSettings
{
    [CommandOption("--json")]
    [Description("Output as JSON")]
    public bool Json { get; init; }

    [CommandOption("--porcelain")]
    [Description("Plain text output for scripting")]
    public bool Porcelain { get; init; }

    [CommandOption("--wide")]
    [Description("Show long table cells in full instead of cutting them to the terminal width")]
    public bool Wide { get; init; }
}

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
public abstract class HausCommand<TSettings>(IAuthService auth) : AsyncCommand<TSettings>
    where TSettings : HausSettings
{
    public override async Task<int> ExecuteAsync(
        CommandContext context,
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

        OutputHelper.ConfigureConsole(settings.Wide);
        try
        {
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
        catch (Exception ex)
        {
            OutputHelper.WriteError(settings, ex);
            return 1;
        }
    }

    protected abstract Task<int> RunAsync(TSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the command runs behind a spinner in an interactive terminal. A command that
    /// prompts returns false, because Spectre.Console cannot prompt while a spinner runs.
    /// </summary>
    protected virtual bool ShowsSpinner(TSettings settings) => true;

    protected static Dictionary<string, object>? ParseJsonData(string? json) =>
        json is not null ? JsonSerializer.Deserialize<Dictionary<string, object>>(json) : null;

    protected static T ParseTyped<T>(string json)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, HassJsonOptions.Default)
                ?? throw new InvalidOperationException(
                    $"--data deserialized to null for {typeof(T).Name}."
                );
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"--data does not match the expected {typeof(T).Name} shape: {ex.Message}",
                ex
            );
        }
    }

    protected static ValidationResult ValidateJsonData(string? json)
    {
        if (json is null)
            return ValidationResult.Success();
        try
        {
            JsonDocument.Parse(json);
            return ValidationResult.Success();
        }
        catch (JsonException)
        {
            return ValidationResult.Error("--data must be valid JSON.");
        }
    }
}
