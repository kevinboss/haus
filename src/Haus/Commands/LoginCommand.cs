using System.ComponentModel;
using Haus.Auth;
using Haus.Output;
using JetBrains.Annotations;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands;

[UsedImplicitly]
public sealed class LoginCommand(IAuthService authService) : AsyncCommand<LoginCommand.Settings>
{
    private const string DefaultUrl = "http://homeassistant.local:8123";
    private const string EnvVarUrl = "HASS_URL";

    [UsedImplicitly(ImplicitUseTargetFlags.Members)]
    public sealed class Settings : CommandSettings, IOutputSettings
    {
        [CommandArgument(0, "[url]")]
        [Description(
            "Home Assistant URL (default: HASS_URL env var or http://homeassistant.local:8123)"
        )]
        public string? Url { get; init; }

        [CommandOption("--no-browser")]
        [Description(
            "Print the login URL instead of opening a browser, then accept the pasted redirect URL"
        )]
        public bool NoBrowser { get; init; }

        [CommandOption("--json")]
        [Description("Output as JSON")]
        public bool Json { get; init; }

        [CommandOption("--porcelain")]
        [Description("Plain text output for scripting")]
        public bool Porcelain { get; init; }
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context,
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
