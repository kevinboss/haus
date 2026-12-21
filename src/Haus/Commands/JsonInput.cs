using System.Text.Json;
using Haus.HassClient;

namespace Haus.Commands;

internal static class JsonInput
{
    private const string StdinPath = "-";

    /// <summary>
    /// The JSON object of --data or --from-file, or null when neither is given. A file that is
    /// not valid JSON or holds no object is an error that names it.
    /// </summary>
    public static JsonElement? Read(string? data, string? fromFile)
    {
        var raw = TextInput.Resolve(data, fromFile);
        if (raw is null)
            return null;
        JsonElement json;
        try
        {
            json = JsonSerializer.Deserialize<JsonElement>(raw);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                fromFile == StdinPath
                    ? "The JSON read from stdin is not valid."
                    : $"--from-file {fromFile} is not valid JSON."
            );
        }
        if (json.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException(NotAnObject(Source(fromFile)));
        return json;
    }

    /// <summary>
    /// Like <see cref="Read"/>, deserialized to <typeparamref name="T"/>. JSON of another
    /// shape is an error that names where it came from and the keys at fault.
    /// <paramref name="reject"/> may refuse the JSON first: it returns what is wrong, worded
    /// to follow the name of the source, such as "uses the old key trigger. Use triggers."
    /// </summary>
    public static T? ReadAs<T>(
        string? data,
        string? fromFile,
        Func<JsonElement, string?>? reject = null
    )
        where T : class
    {
        if (Read(data, fromFile) is not { } json)
            return null;
        var source = Source(fromFile);
        if (reject?.Invoke(json) is { } problem)
            throw new InvalidOperationException($"{source} {problem}");
        if (MissingKeys<T>(json) is [_, ..] missing)
            throw new InvalidOperationException($"{source} is missing {JoinKeys(missing)}.");
        try
        {
            return json.Deserialize<T>(HassJsonOptions.Default)
                ?? throw new InvalidOperationException($"{source} is null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"{source} has a value of the wrong type at {ex.Path ?? "$"}.",
                ex
            );
        }
    }

    private static List<string> MissingKeys<T>(JsonElement json) =>
        HassJsonOptions
            .Default.GetTypeInfo<T>()
            .Properties.Where(p => p.IsRequired && !json.TryGetProperty(p.Name, out _))
            .Select(p => p.Name)
            .ToList();

    private static string JoinKeys(List<string> keys) =>
        keys.Count == 1 ? keys[0] : $"{string.Join(", ", keys[..^1])} and {keys[^1]}";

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

        return ValidateObject(data, "--data");
    }

    /// <summary>An error naming <paramref name="option"/> when its value is not a JSON object.</summary>
    public static string? ValidateObject(string? json, string option)
    {
        if (json is null)
            return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? null
                : NotAnObject(option);
        }
        catch (JsonException)
        {
            return $"{option} must be valid JSON.";
        }
    }

    internal static string NotAnObject(string source) =>
        $"{source} must be a JSON object, like {{\"key\": \"value\"}}.";

    private static string Source(string? fromFile) =>
        fromFile switch
        {
            null => "--data",
            StdinPath => "The JSON read from stdin",
            _ => $"--from-file {fromFile}",
        };
}
