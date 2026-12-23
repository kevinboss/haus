using System.CommandLine;
using Haus.Commands;
using Haus.Tests.Output;
using Microsoft.Extensions.DependencyInjection;

namespace Haus.Tests;

[Collection(nameof(OutputHelperTests))]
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
    [InlineData("template render -")]
    [InlineData("statistics clear sensor.energy")]
    [InlineData("state set sensor.x -5")]
    [InlineData("state set sensor.x -- -abc")]
    [InlineData("template render -- -{{1}}")]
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
        var error = Assert.Single(Root.Parse("helper create number --name Volume --max 5").Errors);

        Assert.Equal("Option '--min' is required.", error.Message);
    }

    [Theory]
    [InlineData("helper create number --name Volume --min 0 --max 10 --initial abc")]
    [InlineData("helper create number --name Volume --min 0 --max 10 --initial 1,5")]
    [InlineData("helper create counter --name Visits --initial 1.5")]
    [InlineData("zone update home --lat 1,000")]
    [InlineData("scene activate scene.x --transition NaN")]
    public void A_number_that_does_not_parse_is_an_error(string commandLine)
    {
        Assert.NotEmpty(Root.Parse(commandLine).Errors);
    }

    [Fact]
    public void A_decimal_comma_names_the_option_and_the_value()
    {
        var result = Root.Parse(
            "helper create number --name Volume --min 0 --max 10 --initial 1,5"
        );

        Assert.Equal(
            "--initial takes a number like 1.5, not '1,5'.",
            Assert.Single(result.Errors).Message
        );
    }

    [Fact]
    public void A_value_outside_a_fixed_list_names_the_option_and_its_values() =>
        Assert.Equal(
            "--level must be one of: debug, info, warning, error, critical.",
            Assert.Single(Root.Parse("log get --level bogus").Errors).Message
        );

    [Theory]
    [InlineData("log get -n abc", "--limit takes a whole number like 5, not 'abc'.")]
    [InlineData(
        "helper create counter --name Visits --step 1.5",
        "--step takes a whole number like 5, not '1.5'."
    )]
    public void A_value_that_is_not_a_whole_number_names_the_option_and_the_value(
        string commandLine,
        string expected
    ) => Assert.Equal(expected, Assert.Single(Root.Parse(commandLine).Errors).Message);

    [Fact]
    public void Numbers_with_a_decimal_point_or_an_exponent_parse()
    {
        var result = Root.Parse(
            "helper create number --name Volume --min -2.5 --max 1e3 --step .5"
        );

        Assert.Empty(result.Errors);
        Assert.Equal(-2.5, result.GetValue<double>("--min"));
        Assert.Equal(1000, result.GetValue<double>("--max"));
        Assert.Equal(0.5, result.GetValue<double?>("--step"));
    }

    [Theory]
    [InlineData("history get sensor.x")]
    [InlineData("logbook list")]
    public void Since_defaults_to_one_hour(string commandLine)
    {
        var result = Root.Parse(commandLine);

        Assert.Empty(result.Errors);
        Assert.Equal(TimeWindow.DefaultSince, result.GetValue<string>("--since"));
    }

    [Theory]
    [InlineData("dashboard create --url-path a-b --title T --sidebar maybe")]
    [InlineData("dashboard update a-b --access admins")]
    [InlineData("dashboard update a-b --sidebar")]
    public void A_dashboard_sidebar_or_access_value_outside_the_list_is_an_error(string commandLine)
    {
        Assert.NotEmpty(Root.Parse(commandLine).Errors);
    }

    [Theory]
    [InlineData("log get --level WARNING")]
    [InlineData("log get --level warn")]
    [InlineData("history get sensor.x --statistics Hour")]
    [InlineData("search related x --type Automation")]
    [InlineData("marketplace list --category dashboard")]
    [InlineData("marketplace custom add https://github.com/a/b --category Theme")]
    [InlineData("helper create number --name V --min 0 --max 1 --mode slidr")]
    [InlineData("helper create text --name T --mode secret")]
    [InlineData("statistics list --type max")]
    public void A_value_outside_an_options_list_is_an_error(string commandLine)
    {
        Assert.NotEmpty(Root.Parse(commandLine).Errors);
    }

    [Theory]
    [InlineData("log get --level warning")]
    [InlineData("history get sensor.x --statistics 5minute")]
    [InlineData("search related x --type config_entry")]
    [InlineData("marketplace list --category python_script")]
    [InlineData("marketplace custom add https://github.com/a/b --category theme")]
    [InlineData("helper create number --name V --min 0 --max 1 --mode slider")]
    [InlineData("helper create text --name T --mode password")]
    [InlineData("statistics list --type sum")]
    public void A_value_from_an_options_list_parses(string commandLine)
    {
        Assert.Empty(Root.Parse(commandLine).Errors);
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

    [Fact]
    public async Task Json_and_porcelain_together_exit_with_usage_error()
    {
        var exitCode = await Root.Parse("status --json --porcelain")
            .InvokeAsync(
                new InvocationConfiguration { EnableDefaultExceptionHandler = false },
                TestContext.Current.CancellationToken
            );

        Assert.Equal(Cli.UsageError, exitCode);
    }

    [Fact]
    public async Task Entity_get_with_invalid_entity_id_exits_with_usage_error()
    {
        var exitCode = await Root.Parse("entity get bed_light")
            .InvokeAsync(
                new InvocationConfiguration { EnableDefaultExceptionHandler = false },
                TestContext.Current.CancellationToken
            );

        Assert.Equal(Cli.UsageError, exitCode);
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
