using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.App;

public sealed class AppConfigureCommand(IAuthService auth, IHassClient client)
    : HausCommand<AppConfigureCommand.Settings>(auth)
{
    private static readonly Argument<string> SlugArgument = new("slug")
    {
        Description = "App slug (from `haus app list`)",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description =
            "Options to change as a JSON object. Options left out keep their current value.",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read the options JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AppConfigureCommand, Settings>(
            services,
            "configure",
            "Change an app's options (unlisted options are kept)",
            result => new Settings
            {
                Slug = result.GetRequiredValue(SlugArgument),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            SlugArgument,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Slug { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var input = JsonInput.Read(settings.Data, settings.FromFile)!.Value;
        if (input.ValueKind != JsonValueKind.Object)
        {
            OutputHelper.WriteError(
                settings,
                "Options must be a JSON object, e.g. --data '{\"log_level\": \"debug\"}'."
            );
            return 1;
        }
        var changes = input.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

        var options = await client.Apps.SetOptionsAsync(settings.Slug, changes, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "configured",
                slug = settings.Slug,
                options,
            },
            () =>
            {
                AnsiConsole.MarkupLine(
                    $"[green]Configured[/] [bold]{settings.Slug.EscapeMarkup()}[/] ({string.Join(", ", changes.Keys).EscapeMarkup()})"
                );
                AnsiConsole.MarkupLine(
                    $"[dim]Restart it to apply: haus app restart {settings.Slug.EscapeMarkup()}[/]"
                );
            },
            () => Console.WriteLine(settings.Slug)
        );

        return 0;
    }
}
