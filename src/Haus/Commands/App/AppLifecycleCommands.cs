using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.App;

public abstract class AppLifecycleCommand(
    IAuthService auth,
    IHassClient client,
    AppAction action,
    string pastTense
) : HausCommand<AppLifecycleCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<slug>")]
        [Description("App slug (from `haus app list`)")]
        public required string Slug { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        await client.Apps.RunAsync(settings.Slug, action, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = pastTense, slug = settings.Slug },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]{char.ToUpperInvariant(pastTense[0])}{pastTense[1..]}[/] [bold]{settings.Slug.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.Slug)
        );

        return 0;
    }
}

public sealed class AppStartCommand(IAuthService auth, IHassClient client)
    : AppLifecycleCommand(auth, client, AppAction.Start, "started");

public sealed class AppStopCommand(IAuthService auth, IHassClient client)
    : AppLifecycleCommand(auth, client, AppAction.Stop, "stopped");

public sealed class AppRestartCommand(IAuthService auth, IHassClient client)
    : AppLifecycleCommand(auth, client, AppAction.Restart, "restarted");
