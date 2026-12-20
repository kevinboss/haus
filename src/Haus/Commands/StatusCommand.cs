using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands;

public sealed class StatusCommand(IAuthService auth, IHassClient client)
    : HausCommand<StatusCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<StatusCommand, Settings>(
            services,
            "status",
            "Check Home Assistant API connectivity",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override Task<int> RunAsync(Settings settings, CancellationToken cancellationToken) =>
        ShowAsync(client, settings, cancellationToken);

    internal static async Task<int> ShowAsync(
        IHassClient client,
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var apiStatus = await client.Status.GetAsync(cancellationToken);
        var version = await GetVersionAsync(client, settings, cancellationToken) ?? "";

        OutputHelper.WriteResult(
            settings,
            new { version, message = apiStatus.Message },
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Property")
                    .AddColumn("Value");

                table.AddRow("[bold]Version[/]", version.EscapeMarkup());
                table.AddRow("[bold]Message[/]", apiStatus.Message.EscapeMarkup());

                AnsiConsole.Write(table);
            },
            () =>
            {
                OutputHelper.WriteKeyValue("version", version);
                OutputHelper.WriteKeyValue("message", apiStatus.Message);
            }
        );

        return 0;
    }

    private static async Task<string?> GetVersionAsync(
        IHassClient client,
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return (await client.Config.GetAsync(cancellationToken)).Version;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            OutputHelper.WriteWarning(
                settings,
                $"Could not read the Home Assistant version from /api/config: {ex.Message}"
            );
            return null;
        }
    }
}
