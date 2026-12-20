using System.CommandLine;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.App;

public sealed class AppGetCommand(IAuthService auth, IHassClient client)
    : HausCommand<AppGetCommand.Settings>(auth)
{
    private static readonly Argument<string> SlugArgument = new("slug")
    {
        Description = "App slug (from `haus app list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<AppGetCommand, Settings>(
            services,
            "get",
            "Show an app's details and current options",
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
        var app = await client.Apps.GetAsync(settings.Slug, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            app,
            humanOutput: () => WriteHuman(app),
            porcelainOutput: () => WritePorcelain(app)
        );

        return 0;
    }

    private static void WriteHuman(AppInfo app)
    {
        AnsiConsole.MarkupLine(
            $"[bold]{app.Name.EscapeMarkup()}[/] [dim]({app.Slug.EscapeMarkup()})[/]"
        );
        if (app.Description is not null)
            AnsiConsole.MarkupLine($"[dim]{app.Description.EscapeMarkup()}[/]");
        AnsiConsole.WriteLine();

        var meta = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .AddColumn("Key")
            .AddColumn("Value");
        meta.AddRow("[dim]State[/]", app.State?.EscapeMarkup() ?? "");
        meta.AddRow("[dim]Version[/]", app.Version?.EscapeMarkup() ?? "");
        if (app.UpdateAvailable)
            meta.AddRow("[dim]Update[/]", $"[yellow]{app.VersionLatest?.EscapeMarkup()}[/]");
        meta.AddRow("[dim]Boot[/]", app.Boot?.EscapeMarkup() ?? "");
        AnsiConsole.Write(meta);

        var options = OptionRows(app).ToList();
        if (options.Count == 0)
            return;

        AnsiConsole.WriteLine();
        var table = new Table().Border(TableBorder.Rounded).AddColumn("Option").AddColumn("Value");
        foreach (var (name, value) in options)
            table.AddRow(name.EscapeMarkup(), value.EscapeMarkup());
        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine(
            $"[dim]Change with: haus app configure {app.Slug} --data '{{...}}'[/]"
        );
    }

    private static void WritePorcelain(AppInfo app)
    {
        OutputHelper.WriteKeyValue("slug", app.Slug);
        OutputHelper.WriteKeyValue("name", app.Name);
        OutputHelper.WriteKeyValue("state", app.State ?? "");
        OutputHelper.WriteKeyValue("version", app.Version ?? "");
        OutputHelper.WriteKeyValue("version_latest", app.VersionLatest ?? "");
        OutputHelper.WriteKeyValue("boot", app.Boot ?? "");
        foreach (var (name, value) in OptionRows(app))
            OutputHelper.WriteKeyValue($"options.{name}", value);
    }

    private static IEnumerable<(string Name, string Value)> OptionRows(AppInfo app) =>
        app.Options.ValueKind == JsonValueKind.Object
            ? app
                .Options.EnumerateObject()
                .Select(p =>
                    (
                        p.Name,
                        p.Value.ValueKind == JsonValueKind.String
                            ? p.Value.GetString() ?? ""
                            : p.Value.GetRawText()
                    )
                )
            : [];
}
