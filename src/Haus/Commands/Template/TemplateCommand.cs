using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Template;

public sealed class TemplateCommand(IAuthService auth, IHassClient client)
    : HausCommand<TemplateCommand.Settings>(auth)
{
    private static readonly Argument<string?> TemplateArgument = new("template")
    {
        Description =
            "Jinja2 template to render. Omit it and use --from-file instead (--from-file=- for stdin).",
        Arity = ArgumentArity.ZeroOrOne,
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read template from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<TemplateCommand, Settings>(
            services,
            "render",
            "Render a Jinja2 template against current state",
            result => new Settings
            {
                Template = result.GetValue(TemplateArgument),
                FromFile = result.GetValue(FromFileOption),
            },
            TemplateArgument,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public string? Template { get; init; }

        public string? FromFile { get; init; }

        public override string? Validate()
        {
            if (Template is not null && FromFile is not null)
                return "Positional template and --from-file are mutually exclusive.";
            if (string.IsNullOrWhiteSpace(Template) && FromFile is null)
                return "No template provided. Pass it as an argument or use --from-file <PATH> (--from-file=- for stdin).";
            return null;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var template = TextInput.Resolve(settings.Template, settings.FromFile);
        if (string.IsNullOrWhiteSpace(template))
        {
            OutputHelper.WriteError(
                settings,
                "No template provided. Pass it as an argument or use --from-file <PATH> (--from-file=- for stdin)."
            );
            return 1;
        }

        var rendered = await client.Template.RenderAsync(
            template,
            cancellationToken: cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new { template, rendered },
            humanOutput: () => AnsiConsole.WriteLine(rendered),
            porcelainOutput: () => Console.WriteLine(rendered)
        );

        return 0;
    }
}
