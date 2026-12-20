using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Hass;

public sealed class HassReloadCommand(IAuthService auth, IHassClient client)
    : HausCommand<HassReloadCommand.Settings>(auth)
{
    private static readonly Argument<string> DomainArgument = new("domain")
    {
        Description =
            "What to reload: a domain (automation, script, scene, template, group, input_boolean, ...), 'all', or 'core'",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<HassReloadCommand, Settings>(
            services,
            "reload",
            "Reload a domain's config (automation, script, template, ...), 'all', or 'core'",
            result => new Settings { Domain = result.GetRequiredValue(DomainArgument) },
            DomainArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string Domain { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        // Most domains expose <domain>.reload; 'all' and core config have dedicated homeassistant services.
        var (domain, service) = settings.Domain.ToLowerInvariant() switch
        {
            "all" => ("homeassistant", "reload_all"),
            "core" => ("homeassistant", "reload_core_config"),
            var d => (d, "reload"),
        };

        await client.Services.CallAsync(domain, service, null, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "reloaded", domain = settings.Domain },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Reloaded[/] [bold]{settings.Domain.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.Domain)
        );

        return 0;
    }
}
