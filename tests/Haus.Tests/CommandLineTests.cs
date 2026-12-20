using System.CommandLine;
using Haus.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace Haus.Tests;

public sealed class CommandLineTests
{
    private static readonly RootCommand Root = CommandTree.Build(
        new ServiceCollection().BuildServiceProvider()
    );

    public static TheoryData<string> Commands()
    {
        var data = new TheoryData<string>();
        foreach (var path in Leaves(Root, ""))
            data.Add(path);
        return data;
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void Every_command_runs_something_and_says_what(string path)
    {
        var command = Root.Parse(path).CommandResult.Command;

        Assert.NotNull(command.Action);
        Assert.False(string.IsNullOrWhiteSpace(command.Description), path);
    }

    [Fact]
    public void An_unknown_option_is_an_error()
    {
        var error = Assert.Single(Root.Parse("status --bogus").Errors);

        Assert.Equal("Unrecognized command or argument '--bogus'.", error.Message);
    }

    [Theory]
    [InlineData("login --bogus")]
    [InlineData("statistics clear --bogus")]
    public void An_unknown_option_is_not_taken_as_an_argument(string commandLine)
    {
        var error = Assert.Single(Cli.Errors(Root.Parse(commandLine)));

        Assert.Equal("Unrecognized command or argument '--bogus'.", error);
    }

    [Theory]
    [InlineData("template -")]
    [InlineData("statistics clear sensor.energy")]
    [InlineData("state set sensor.x -5")]
    [InlineData("state set sensor.x -- -abc")]
    [InlineData("template -- -{{1}}")]
    [InlineData("login -- --bogus")]
    public void An_argument_may_be_stdin_an_id_or_a_value_after_a_double_dash(string commandLine)
    {
        Assert.Empty(Cli.Errors(Root.Parse(commandLine)));
    }

    [Theory]
    [InlineData("area create --name @work")]
    [InlineData("state set sensor.x /h")]
    [InlineData("state set sensor.x /?")]
    public void A_value_is_neither_a_response_file_nor_a_help_request(string commandLine)
    {
        var result = Cli.Parse(Root, commandLine.Split(' '));

        Assert.Empty(Cli.Errors(result));
        Assert.Equal(commandLine.Split(' ')[^1], result.Tokens[^1].Value);
    }

    [Fact]
    public void Only_tokens_before_a_double_dash_are_taken_for_options()
    {
        var error = Assert.Single(Cli.Errors(Root.Parse("state set --bogus -- -abc")));

        Assert.Equal("Unrecognized command or argument '--bogus'.", error);
    }

    [Fact]
    public void V_is_short_for_version()
    {
        using var output = new StringWriter();

        var exitCode = Root.Parse("-v").Invoke(new InvocationConfiguration { Output = output });

        Assert.Equal(0, exitCode);
        Assert.Matches(@"^\d+\.\d+\.\d+", output.ToString());
    }

    [Fact]
    public void A_missing_required_option_is_an_error()
    {
        var error = Assert.Single(Root.Parse("helper create-number --name Volume --max 5").Errors);

        Assert.Equal("Option '--min' is required.", error.Message);
    }

    [Fact]
    public void Wait_without_a_duration_leaves_the_next_option_alone()
    {
        var result = Root.Parse("hass restart --wait --json");

        Assert.Empty(result.Errors);
        Assert.True(result.GetValue(OutputOptions.Json));
    }

    [Fact]
    public void Step_data_can_be_given_more_than_once()
    {
        Assert.Empty(
            Root.Parse("integration configure entry --step-data a={} --step-data b={}").Errors
        );
    }

    [Fact]
    public void Hacs_is_another_name_for_marketplace()
    {
        var command = Root.Parse("hacs custom list").CommandResult.Command;

        Assert.Equal("list", command.Name);
        Assert.Equal("custom", Assert.IsType<Command>(command.Parents.Single()).Name);
    }

    [Fact]
    public void The_fish_completion_script_knows_the_commands()
    {
        var script = CompletionScript("fish");

        Assert.Contains("case dashboard", script, StringComparison.Ordinal);
        Assert.Contains("case marketplace hacs", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("zsh")]
    [InlineData("fish")]
    [InlineData("pwsh")]
    [InlineData("nushell")]
    public void A_completion_script_has_unix_line_endings(string shell)
    {
        Assert.DoesNotContain('\r', CompletionScript(shell));
    }

    [Fact]
    public void A_group_of_commands_alone_is_an_error()
    {
        Assert.NotEmpty(Root.Parse("dashboard").Errors);
    }

    [Fact]
    public async Task A_command_that_throws_fails_with_an_error_instead_of_a_crash()
    {
        var root = new RootCommand
        {
            OutputOptions.Json,
            Cli.Define<ThrowingCommand, ThrowingCommand.Settings>(
                new ServiceCollection().BuildServiceProvider(),
                "boom",
                "Throws",
                _ => new()
            ),
        };

        var exitCode = await root.Parse("boom --json")
            .InvokeAsync(
                new InvocationConfiguration { EnableDefaultExceptionHandler = false },
                TestContext.Current.CancellationToken
            );

        Assert.Equal(1, exitCode);
    }

    private sealed class ThrowingCommand : CliCommand<ThrowingCommand.Settings>
    {
        public sealed record Settings : HausSettings;

        public override Task<int> ExecuteAsync(
            Settings settings,
            CancellationToken cancellationToken
        ) => throw new IOException("Disk full.");
    }

    private static string CompletionScript(string shell)
    {
        using var output = new StringWriter();
        var exitCode = Cli.WriteCompletionScript(Root.Parse($"completions script {shell}"), output);
        Assert.Equal(0, exitCode);
        return output.ToString();
    }

    private static IEnumerable<string> Leaves(Command command, string path) =>
        command.Subcommands.Count == 0
            ? [path.Trim()]
            : command.Subcommands.SelectMany(c => Leaves(c, $"{path} {c.Name}"));
}
