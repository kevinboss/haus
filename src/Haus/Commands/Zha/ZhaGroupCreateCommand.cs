using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public sealed class ZhaGroupCreateCommand(IAuthService auth, IHassClient client)
    : HausCommand<ZhaGroupCreateCommand.Settings>(auth)
{
    private static readonly Option<string> NameOption = new("--name")
    {
        Description = "Display name for the Zigbee group",
        HelpName = "NAME",
        Required = true,
    };

    private static readonly Option<string[]> MemberOption = new("--member")
    {
        Description =
            "Member as <ieee>[/<endpoint_id>] (repeatable or comma-separated, endpoint defaults to 1)",
        HelpName = "IEEE[/ENDPOINT]",
    };

    private static readonly Option<int?> GroupIdOption = new("--group-id")
    {
        CustomParser = Cli.WholeNumber,
        Description = "Optional positive Zigbee group ID (auto-assigned if omitted)",
        HelpName = "GROUP_ID",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ZhaGroupCreateCommand, Settings>(
            services,
            "create",
            "Create a ZHA Zigbee group",
            result => new Settings
            {
                Name = result.GetRequiredValue(NameOption),
                Members = result.GetValue(MemberOption) ?? [],
                GroupId = result.GetValue(GroupIdOption),
            },
            NameOption,
            MemberOption,
            GroupIdOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Name { get; init; }

        public string[] Members { get; init; } = [];

        public int? GroupId { get; init; }

        public override string? Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
                return "--name cannot be empty.";
            if (GroupId is <= 0)
                return "--group-id must be a positive integer.";
            var (_, error) = ZhaMemberParser.ParseAll(Members);
            return error;
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var (members, _) = ZhaMemberParser.ParseAll(settings.Members);
        var created = await client.Zha.CreateGroupAsync(
            settings.Name,
            members.Count > 0 ? members : null,
            settings.GroupId,
            cancellationToken
        );

        OutputHelper.WriteResult(
            settings,
            created,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]Created[/] ZHA group [bold]{created.GroupId}[/]: \"{created.Name.EscapeMarkup()}\" ({OutputHelper.Count(created.Members.Count, "member")})"
                ),
            () => Console.WriteLine(created.GroupId)
        );

        return 0;
    }
}
