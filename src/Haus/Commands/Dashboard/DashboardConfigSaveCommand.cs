using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Dashboard;

public sealed class DashboardConfigSaveCommand(IAuthService auth, IHassClient client)
    : HausCommand<DashboardConfigSaveCommand.Settings>(auth)
{
    private static readonly Argument<string> UrlPathArgument = new("url_path")
    {
        Description = "Dashboard URL path ('lovelace' for the default)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Full dashboard config as JSON (must contain a 'views' array)",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read config JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<DashboardConfigSaveCommand, Settings>(
            services,
            "save",
            "Replace a dashboard's config (views/cards)",
            result => new Settings
            {
                UrlPath = result.GetRequiredValue(UrlPathArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            UrlPathArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string UrlPath { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var config = JsonInput.Read(settings.Data, settings.FromFile)!.Value;
        if (config.ValueKind != JsonValueKind.Object || !config.TryGetProperty("views", out _))
        {
            OutputHelper.WriteError(
                settings,
                "Config must be a JSON object containing a 'views' array."
            );
            return 1;
        }

        var entry = await DashboardLookup.FindAsync(client, settings.UrlPath, cancellationToken);
        if (entry is null)
        {
            OutputHelper.WriteError(settings, DashboardLookup.NotFound(settings.UrlPath));
            return 1;
        }
        if (DashboardLookup.IsRegistered(entry) && entry.Mode != DashboardLookup.StorageMode)
        {
            OutputHelper.WriteError(
                settings,
                $"Dashboard '{settings.UrlPath}' is in '{entry.Mode}' mode; only storage-mode dashboards are editable."
            );
            return 1;
        }

        await client.Lovelace.SaveConfigAsync(
            DashboardLookup.ConfigUrlPath(settings.UrlPath),
            config,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { action = "saved", url_path = settings.UrlPath },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Saved[/] config for [bold]{settings.UrlPath.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.UrlPath)
        );

        return 0;
    }
}
