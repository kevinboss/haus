using System.CommandLine;
using Haus.Auth;
using Haus.Output;
using JetBrains.Annotations;
using Spectre.Console;

namespace Haus.Commands;

[UsedImplicitly]
public sealed class LoginCommand(IAuthService authService) : CliCommand<LoginCommand.Settings>
{
    private const string DefaultUrl = "http://homeassistant.local:8123";
    private const string EnvVarUrl = "HASS_URL";

    private static readonly Argument<string?> UrlArgument = new("url")
    {
        Description =
            "Home Assistant URL (default: HASS_URL env var or http://homeassistant.local:8123)",
        Arity = ArgumentArity.ZeroOrOne,
    };

    private static readonly Option<bool> NoBrowserOption = new("--no-browser")
    {
        Description =
            "Print the login URL instead of opening a browser, then accept the pasted redirect URL",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LoginCommand, Settings>(
            services,
            "login",
            "Authenticate with Home Assistant via OAuth2 browser login",
            result => new Settings
            {
                Url = result.GetValue(UrlArgument),
                NoBrowser = result.GetValue(NoBrowserOption),
            },
            UrlArgument,
            NoBrowserOption
        );

    [UsedImplicitly(ImplicitUseTargetFlags.Members)]
    public sealed record Settings : HausSettings
    {
        public string? Url { get; init; }

        public bool NoBrowser { get; init; }
    }

    public override async Task<int> ExecuteAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var url = settings.Url ?? Environment.GetEnvironmentVariable(EnvVarUrl) ?? DefaultUrl;

        if (!settings.Json)
            AnsiConsole.MarkupLine(
                $"[dim]Logging in to[/] [blue]{url.EscapeMarkup()}[/][dim]...[/]"
            );

        try
        {
            await authService.LoginAsync(url, settings.NoBrowser, cancellationToken);
            OutputHelper.WriteResult(
                settings,
                new { status = "ok", url },
                () => AnsiConsole.MarkupLine("[green]Login successful![/] Token saved."),
                () => Console.WriteLine("ok")
            );
            return 0;
        }
        catch (Exception ex)
        {
            OutputHelper.WriteError(settings, ex);
            return 1;
        }
    }
}
