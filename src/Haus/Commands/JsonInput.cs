using System.Text.Json;
using Haus.HassClient;
using Spectre.Console;

namespace Haus.Commands;

internal static class JsonInput
{
    private const string StdinPath = "-";

    /// <summary>
    /// The parsed JSON of --data or --from-file, or null when neither is given. A file that is
    /// not valid JSON is an error that names it.
    /// </summary>
    public static JsonElement? Read(string? data, string? fromFile)
    {
        var raw = TextInput.Resolve(data, fromFile);
        if (raw is null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(raw);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                fromFile == StdinPath
                    ? "The JSON read from stdin is not valid."
                    : $"--from-file {fromFile} is not valid JSON."
            );
        }
    }

    /// <summary>
    /// Like <see cref="Read"/>, deserialized to <typeparamref name="T"/>. JSON of another
    /// shape is an error that names where it came from.
    /// </summary>
    public static T? ReadAs<T>(string? data, string? fromFile)
        where T : class
    {
        if (Read(data, fromFile) is not { } json)
            return null;
        var source = fromFile switch
        {
            null => "--data",
            StdinPath => "The JSON read from stdin",
            _ => $"--from-file {fromFile}",
        };
        try
        {
            return json.Deserialize<T>(HassJsonOptions.Default)
                ?? throw new InvalidOperationException($"{source} is null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"{source} does not match the expected {typeof(T).Name} shape: {ex.Message}",
                ex
            );
        }
    }

    public static ValidationResult ValidateRequired(string? data, string? fromFile)
    {
        if (data is null && fromFile is null)
            return ValidationResult.Error(
                "Provide --data <JSON> or --from-file <PATH> (use --from-file=- for stdin)."
            );
        return ValidateOptional(data, fromFile);
    }

    public static ValidationResult ValidateOptional(string? data, string? fromFile)
    {
        if (data is not null && fromFile is not null)
            return ValidationResult.Error("--data and --from-file are mutually exclusive.");

        if (fromFile is not null and not StdinPath && !File.Exists(fromFile))
            return ValidationResult.Error($"--from-file path not found: {fromFile}.");

        return ValidateJson(data, "--data");
    }

    /// <summary>An error naming <paramref name="option"/> when its value is not valid JSON.</summary>
    public static ValidationResult ValidateJson(string? json, string option)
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
            return ValidationResult.Error($"{option} must be valid JSON.");
        }
    }
}
