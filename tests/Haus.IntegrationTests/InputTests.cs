namespace Haus.IntegrationTests;

public sealed class InputTests(HassFixture hass) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("haus-it-input-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task A_missing_from_file_fails_before_anything_runs()
    {
        var missing = Path.Combine(_folder, "missing.json");

        var run = await hass.HausAsync("event", "fire", "input_check", "--from-file", missing);

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Contains(
            $"--from-file path not found: {missing}.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task A_from_file_that_is_not_json_fails()
    {
        var file = Path.Combine(_folder, "broken.json");
        await File.WriteAllTextAsync(file, "{ not json", TestContext.Current.CancellationToken);

        var run = await hass.HausAsync("event", "fire", "input_check", "--from-file", file);

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            $"--from-file {file} is not valid JSON.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task An_unknown_option_fails_before_anything_runs()
    {
        var run = await hass.HausAsync("status", "--bogus");

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Empty(run.Out);
        Assert.Contains(
            "Unrecognized command or argument '--bogus'.",
            run.Err,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task A_command_line_error_comes_as_json_with_json()
    {
        var run = await hass.HausAsync("status", "--bogus", "--json");

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Empty(run.Out);
        Assert.Equal("Unrecognized command or argument '--bogus'.", run.JsonError);
    }

    [Fact]
    public async Task Log_refuses_a_level_it_does_not_know()
    {
        var run = await hass.HausAsync("log", "--level", "warn");

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Empty(run.Out);
        Assert.Contains(
            "--level must be one of: debug, info, warning, error, critical.",
            run.Text,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("min", "helper", "create-number", "--name", "Volume", "--max", "5")]
    [InlineData("name", "label", "create", "--color", "red")]
    public async Task A_missing_required_option_fails_before_anything_runs(
        string option,
        params string[] args
    )
    {
        var run = await hass.HausAsync(args);

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Empty(run.Out);
        Assert.Contains($"Option '--{option}' is required.", run.Err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task State_set_refuses_attributes_that_are_not_json()
    {
        var run = await hass.HausAsync(
            "state",
            "set",
            "sensor.input_check",
            "on",
            "--attributes",
            "{ not json"
        );

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Contains("--attributes must be valid JSON.", run.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Service_call_refuses_data_that_is_not_an_object()
    {
        var run = await hass.HausAsync(
            "service",
            "call",
            "light.turn_on",
            "--json",
            "--data",
            "[1]"
        );

        Assert.True(run.ExitCode == ExitCodes.InvalidSettings, run.ToString());
        Assert.Equal("""--data must be a JSON object, like {"key": "value"}.""", run.JsonError);
    }
}
