using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Haus.HassClient;
using Haus.Output;

namespace Haus.Tests.Output;

[Collection(nameof(OutputHelperTests))]
public sealed partial class OutputHelperTests : IDisposable
{
    private sealed record Settings(bool Json = false, bool Porcelain = false) : IOutputSettings;

    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
    private readonly StringWriter _out = new() { NewLine = "\n" };
    private readonly StringWriter _error = new() { NewLine = "\n" };

    public OutputHelperTests()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
    }

    [Fact]
    public void Columns_are_tab_separated_below_a_header_line()
    {
        OutputHelper.WriteColumns(
            ["ENTITY_ID", "STATE", "NAME"],
            [
                ["light.kitchen", "on", "Kitchen light"],
                ["sensor.temp", "21.4", ""],
            ]
        );

        Assert.Equal(
            "ENTITY_ID\tSTATE\tNAME\nlight.kitchen\ton\tKitchen light\nsensor.temp\t21.4\t\n",
            _out.ToString()
        );
    }

    [Fact]
    public void Columns_without_rows_still_print_the_header()
    {
        OutputHelper.WriteColumns(["ID", "NAME"], []);

        Assert.Equal("ID\tNAME\n", _out.ToString());
    }

    [Fact]
    public void Key_value_is_one_tab_separated_line()
    {
        OutputHelper.WriteKeyValue("entity_id", "light.kitchen");

        Assert.Equal("entity_id\tlight.kitchen\n", _out.ToString());
    }

    [Fact]
    public void Json_mode_writes_indented_snake_case_and_skips_the_other_outputs()
    {
        var data = new EntityRegistryUpdate(NewEntityId: "light.new");

        OutputHelper.WriteResult(
            new Settings(Json: true, Porcelain: true),
            data,
            () => Assert.Fail("human output must not run"),
            () => Assert.Fail("porcelain output must not run")
        );

        Assert.Equal("{\n  \"new_entity_id\": \"light.new\"\n}\n", _out.ToString());
    }

    [Fact]
    public void Porcelain_mode_runs_only_the_porcelain_output()
    {
        var calls = new List<string>();

        OutputHelper.WriteResult(
            new Settings(Porcelain: true),
            "data",
            () => calls.Add("human"),
            () => calls.Add("porcelain")
        );

        Assert.Equal(["porcelain"], calls);
        Assert.Equal("", _out.ToString());
    }

    [Fact]
    public void Default_mode_runs_only_the_human_output()
    {
        var calls = new List<string>();

        OutputHelper.WriteResult(
            new Settings(),
            "data",
            () => calls.Add("human"),
            () => calls.Add("porcelain")
        );

        Assert.Equal(["human"], calls);
    }

    [Fact]
    public void Human_mode_reports_errors_and_warnings_on_stderr()
    {
        var settings = new Settings();

        OutputHelper.WriteError(settings, "Entity not found");
        OutputHelper.WriteWarning(settings, "Check your dashboards");

        Assert.Equal("", _out.ToString());
        var stderr = AnsiEscape().Replace(_error.ToString(), "");
        Assert.Contains("Error: Entity not found", stderr);
        Assert.Contains("Warning: Check your dashboards", stderr);
    }

    [Fact]
    public void Json_mode_reports_errors_and_warnings_as_json_on_stderr()
    {
        var settings = new Settings(Json: true);

        OutputHelper.WriteError(settings, new InvalidOperationException("Entity not found"));
        OutputHelper.WriteWarning(settings, "Check your dashboards");

        Assert.Equal("", _out.ToString());
        var lines = _error.ToString().Split("}\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        using var error = JsonDocument.Parse(lines[0] + "}");
        using var warning = JsonDocument.Parse(lines[1] + "}");
        Assert.Equal("Entity not found", error.RootElement.GetProperty("error").GetString());
        Assert.Equal(
            "Check your dashboards",
            warning.RootElement.GetProperty("warning").GetString()
        );
    }

    [Fact]
    public void Timestamps_are_iso_with_their_offset_in_any_culture()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
        try
        {
            var time = new DateTimeOffset(2026, 12, 21, 9, 10, 0, TimeSpan.FromHours(1));

            Assert.Equal("2026-12-21T09:10:00.0000000+01:00", OutputHelper.Timestamp(time));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData(0, "0 backups")]
    [InlineData(1, "1 backup")]
    [InlineData(2, "2 backups")]
    public void Counts_use_the_singular_only_for_one(int count, string expected) =>
        Assert.Equal(expected, OutputHelper.Count(count, "backup"));

    [Theory]
    [InlineData(1, "1 entry")]
    [InlineData(3, "3 entries")]
    public void Counts_take_an_irregular_plural(int count, string expected) =>
        Assert.Equal(expected, OutputHelper.Count(count, "entry", "entries"));

    [GeneratedRegex(@"\x1b\[[0-9;]*m")]
    private static partial Regex AnsiEscape();
}
