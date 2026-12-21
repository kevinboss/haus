using System.CommandLine;
using System.Text.Json;
using Haus.Commands;
using Haus.Tests.Output;
using Microsoft.Extensions.DependencyInjection;

namespace Haus.Tests;

[Collection(nameof(OutputHelperTests))]
public sealed class UsageErrorTests : IDisposable
{
    private const int UsageError = 255;

    private static readonly RootCommand Root = CommandTree.Build(
        new ServiceCollection().BuildServiceProvider()
    );

    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
    private readonly StringWriter _out = new() { NewLine = "\n" };
    private readonly StringWriter _error = new() { NewLine = "\n" };

    public UsageErrorTests()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
    }

    private static Task<int> RunAsync(params string[] args) => Cli.InvokeAsync(Root.Parse(args));

    [Fact]
    public async Task A_command_line_error_goes_to_stderr_and_exits_255()
    {
        var exitCode = await RunAsync("status", "--bogus");

        Assert.Equal(UsageError, exitCode);
        Assert.Equal("", _out.ToString());
        Assert.Contains("Unrecognized command or argument '--bogus'.", _error.ToString());
    }

    [Fact]
    public async Task A_command_line_error_comes_as_json_with_json()
    {
        var exitCode = await RunAsync("status", "--bogus", "--json");

        Assert.Equal(UsageError, exitCode);
        Assert.Equal("", _out.ToString());
        using var error = JsonDocument.Parse(_error.ToString());
        Assert.Equal(
            "Unrecognized command or argument '--bogus'.",
            error.RootElement.GetProperty("error").GetString()
        );
    }

    [Theory]
    [InlineData("Duration 'soon'", "hass", "restart", "--wait", "soon")]
    [InlineData(
        "--attributes must be valid JSON.",
        "state",
        "set",
        "sensor.input_check",
        "on",
        "--attributes",
        "{ not json"
    )]
    [InlineData(
        """--data must be a JSON object, like {"key": "value"}.""",
        "service",
        "call",
        "light.turn_on",
        "--data",
        "[1]"
    )]
    [InlineData(
        "light.kitchen_lights is not an automation. Run `haus automation list` to see them.",
        "automation",
        "enable",
        "light.kitchen_lights"
    )]
    [InlineData(
        "--from-file path not found: /no/such/file.json.",
        "event",
        "fire",
        "input_check",
        "--from-file",
        "/no/such/file.json"
    )]
    public async Task Settings_a_command_refuses_exit_255_before_anything_runs(
        string message,
        params string[] args
    )
    {
        var exitCode = await RunAsync(args);

        Assert.Equal(UsageError, exitCode);
        Assert.Equal("", _out.ToString());
        Assert.Contains(
            message,
            string.Join(
                ' ',
                _error.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            )
        );
    }
}
