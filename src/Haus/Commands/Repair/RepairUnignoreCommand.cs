using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Repair;

public sealed class RepairUnignoreCommand(IAuthService auth, IHassClient client)
    : HausCommand<RepairUnignoreCommand.Settings>(auth)
{
    private static readonly Argument<string> DomainArgument = new("domain")
    {
        Description = "Integration domain that raised the issue (from `haus repair list`)",
    };

    private static readonly Argument<string> IssueIdArgument = new("issue_id")
    {
        Description = "Issue ID (from `haus repair list`)",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<RepairUnignoreCommand, Settings>(
            services,
            "unignore",
            "Surface a previously dismissed issue again",
            result => new Settings
            {
                Domain = result.GetRequiredValue(DomainArgument),
                IssueId = result.GetRequiredValue(IssueIdArgument),
            },
            DomainArgument,
            IssueIdArgument
        );

    public sealed record Settings : HausSettings
    {
        public required string Domain { get; init; }

        public required string IssueId { get; init; }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        await client.Repairs.SetIgnoredAsync(
            settings.Domain,
            settings.IssueId,
            false,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "unignored",
                domain = settings.Domain,
                issue_id = settings.IssueId,
            },
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Unignored[/] [bold]{settings.Domain.EscapeMarkup()}/{settings.IssueId.EscapeMarkup()}[/]"
                ),
            () => OutputHelper.WriteKeyValue(settings.Domain, settings.IssueId)
        );

        return 0;
    }
}
