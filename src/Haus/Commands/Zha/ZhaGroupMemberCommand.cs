using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Zha;

public abstract class ZhaGroupMemberCommand(IAuthService auth)
    : HausCommand<ZhaGroupMemberCommand.Settings>(auth)
{
    private static readonly Argument<int> GroupIdArgument = new("group_id")
    {
        CustomParser = result => Cli.WholeNumber(result) ?? 0,
        Description = "ZHA group ID (from `haus zha group list`)",
    };

    private static readonly Option<string[]> MemberOption = new("--member")
    {
        Description =
            "Member as <ieee>[/<endpoint_id>] (repeatable or comma-separated, endpoint defaults to 1)",
        HelpName = "IEEE[/ENDPOINT]",
        Required = true,
    };

    protected static Command DefineCommand<TCommand>(
        IServiceProvider services,
        string name,
        string description
    )
        where TCommand : ZhaGroupMemberCommand =>
        Cli.Define<TCommand, Settings>(
            services,
            name,
            description,
            result => new Settings
            {
                GroupId = result.GetRequiredValue(GroupIdArgument),
                Members = result.GetRequiredValue(MemberOption),
            },
            GroupIdArgument,
            MemberOption
        );

    public sealed record Settings : HausSettings
    {
        public required int GroupId { get; init; }

        public required string[] Members { get; init; }

        public override string? Validate()
        {
            if (GroupId <= 0)
                return "group_id must be a positive integer.";
            var (parsed, error) = ZhaMemberParser.ParseAll(Members);
            if (error is not null)
                return error;
            return parsed.Count == 0 ? "Pass at least one member with --member." : null;
        }
    }

    protected abstract string Verb { get; }

    protected abstract Task<ZhaGroup> MutateAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken
    );

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var (members, _) = ZhaMemberParser.ParseAll(settings.Members);
        var updated = await MutateAsync(settings.GroupId, members, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            updated,
            () =>
                AnsiConsole.MarkupLine(
                    $"[green]{Verb}[/] {OutputHelper.Count(members.Count, "member")} on ZHA group [bold]{updated.GroupId}[/]: \"{updated.Name.EscapeMarkup()}\" ({OutputHelper.Count(updated.Members.Count, "member")} total)"
                ),
            () => Console.WriteLine(updated.GroupId)
        );

        return 0;
    }
}

public sealed class ZhaGroupMemberAddCommand(IAuthService auth, IHassClient client)
    : ZhaGroupMemberCommand(auth)
{
    public static Command Define(IServiceProvider services) =>
        DefineCommand<ZhaGroupMemberAddCommand>(
            services,
            "add",
            "Add members to a ZHA Zigbee group"
        );

    protected override string Verb => "Added";

    protected override Task<ZhaGroup> MutateAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken
    ) => client.Zha.AddGroupMembersAsync(groupId, members, cancellationToken);
}

public sealed class ZhaGroupMemberRemoveCommand(IAuthService auth, IHassClient client)
    : ZhaGroupMemberCommand(auth)
{
    public static Command Define(IServiceProvider services) =>
        DefineCommand<ZhaGroupMemberRemoveCommand>(
            services,
            "remove",
            "Remove members from a ZHA Zigbee group"
        );

    protected override string Verb => "Removed";

    protected override Task<ZhaGroup> MutateAsync(
        int groupId,
        IReadOnlyList<ZhaGroupMemberRef> members,
        CancellationToken cancellationToken
    ) => client.Zha.RemoveGroupMembersAsync(groupId, members, cancellationToken);
}
