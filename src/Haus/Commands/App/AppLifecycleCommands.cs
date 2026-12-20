using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.App;

public abstract class AppLifecycleCommand(
    IAuthService auth,
    IHassClient client,
    AppAction action,
    string pastTense
) : HausCommand<AppLifecycleCommand.Settings>(auth)
{
    private static readonly Argument<string> SlugArgument = new("slug")
    {
        Description = "App slug (from `haus app list`)",
    };

    protected static Command Define<TCommand>(
        IServiceProvider services,
        string name,
        string description
    )
        where TCommand : AppLifecycleCommand =>
        Cli.Define<TCommand, Settings>(
            services,
            name,
            description,
            result => new Settings { Slug = result.GetRequiredValue(SlugArgument) },
            SlugArgument
        );

    public sealed record Settings : HausSettings
    {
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
    : AppLifecycleCommand(auth, client, AppAction.Start, "started")
{
    public static Command Define(IServiceProvider services) =>
        Define<AppStartCommand>(services, "start", "Start an app");
}

public sealed class AppStopCommand(IAuthService auth, IHassClient client)
    : AppLifecycleCommand(auth, client, AppAction.Stop, "stopped")
{
    public static Command Define(IServiceProvider services) =>
        Define<AppStopCommand>(services, "stop", "Stop an app");
}

public sealed class AppRestartCommand(IAuthService auth, IHassClient client)
    : AppLifecycleCommand(auth, client, AppAction.Restart, "restarted")
{
    public static Command Define(IServiceProvider services) =>
        Define<AppRestartCommand>(services, "restart", "Restart an app");
}
