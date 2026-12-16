using System.Text.Json;

namespace Haus.Auth;

public static class TokenStore
{
    private const string AppFolder = "haus";
    private const string FileName = "tokens.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static bool Exists => FilePath is { } path && File.Exists(path);

    internal static string? FilePath
    {
        get
        {
            var appData = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolderOption.Create
            );
            return string.IsNullOrEmpty(appData)
                ? null
                : Path.Combine(appData, AppFolder, FileName);
        }
    }

    public static async Task<TokenData?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (FilePath is not { } path || !File.Exists(path))
            return null;

        var json = await File.ReadAllTextAsync(path, cancellationToken);
        return JsonSerializer.Deserialize<TokenData>(json);
    }

    public static async Task SaveAsync(
        TokenData tokenData,
        CancellationToken cancellationToken = default
    )
    {
        var path = FilePath
            ?? throw new InvalidOperationException(
                "Found no user application data folder to save the tokens in. Set HASS_URL/HASS_TOKEN instead."
            );

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var json = JsonSerializer.Serialize(tokenData, JsonOptions);
        await File.WriteAllTextAsync(path, json, cancellationToken);

        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
