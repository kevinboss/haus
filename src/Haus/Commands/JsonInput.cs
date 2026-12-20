using System.Text.Json;
using Haus.HassClient;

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

    public static string? ValidateRequired(string? data, string? fromFile)
    {
        if (data is null && fromFile is null)
            return "Provide --data <JSON> or --from-file <PATH> (use --from-file=- for stdin).";
        return ValidateOptional(data, fromFile);
    }

    public static string? ValidateOptional(string? data, string? fromFile)
    {
        if (data is not null && fromFile is not null)
            return "--data and --from-file are mutually exclusive.";

        if (fromFile is not null and not StdinPath && !File.Exists(fromFile))
            return $"--from-file path not found: {fromFile}.";

        return ValidateJson(data, "--data");
    }

    /// <summary>An error naming <paramref name="option"/> when its value is not valid JSON.</summary>
    public static string? ValidateJson(string? json, string option)
    {
        if (json is null)
            return null;
        try
        {
            JsonDocument.Parse(json);
            return null;
        }
        catch (JsonException)
        {
            return $"{option} must be valid JSON.";
        }
    }
}
