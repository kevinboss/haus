using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Label;

public sealed class LabelDeleteCommand(IAuthService auth, IHassClient client)
    : HausCommand<LabelDeleteCommand.Settings>(auth)
{
    private static readonly Argument<string> LabelIdArgument = new("label_id")
    {
        Description = "Label ID to delete from the registry",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<LabelDeleteCommand, Settings>(
            services,
            "delete",
            "Delete a label",
            result => new Settings { LabelId = result.GetRequiredValue(LabelIdArgument) },
            LabelIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string LabelId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        if (await client.Label.GetAsync(settings.LabelId, cancellationToken) is null)
        {
            OutputHelper.WriteError(settings, $"Label '{settings.LabelId}' not found in registry.");
            return 1;
        }

        await client.Label.DeleteAsync(settings.LabelId, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "deleted", id = settings.LabelId },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Deleted[/] [bold]{settings.LabelId.EscapeMarkup()}[/]"
                ),
            () => Console.WriteLine(settings.LabelId)
        );

        return 0;
    }
}
