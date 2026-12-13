using System.ComponentModel;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.App;

public sealed class AppConfigureCommand(IAuthService auth, IHassClient client)
    : HausCommand<AppConfigureCommand.Settings>(auth)
{
    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<slug>")]
        [Description("App slug (from `haus app list`)")]
        public required string Slug { get; init; }

        [CommandOption("--data <JSON>")]
        [Description(
            "Options to change as a JSON object. Options left out keep their current value."
        )]
        public string? Data { get; init; }

        [CommandOption("--from-file <PATH>")]
        [Description("Read the options JSON from a file (use --from-file=- for stdin)")]
        public string? FromFile { get; init; }

        public override ValidationResult Validate() => JsonInput.ValidateRequired(Data, FromFile);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        using var doc = JsonDocument.Parse(TextInput.Resolve(settings.Data, settings.FromFile)!);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            OutputHelper.WriteError(
                settings,
                "Options must be a JSON object, e.g. --data '{\"log_level\": \"debug\"}'."
            );
            return 1;
        }
        var changes = doc
            .RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.Clone());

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
