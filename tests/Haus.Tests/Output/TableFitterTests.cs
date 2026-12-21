using Haus.Output;
using Spectre.Console;

namespace Haus.Tests.Output;

public sealed class TableFitterTests
{
    private const int ConsoleWidth = 40;

    private static string[] Render(Table table)
    {
        var writer = new StringWriter();
        var console = AnsiConsole.Create(
            new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.No,
                ColorSystem = ColorSystemSupport.NoColors,
                Out = new AnsiConsoleOutput(writer),
            }
        );
        console.Profile.Width = ConsoleWidth;
        console.Pipeline.Attach(new TableFitter());
        console.Write(table);
        return writer.ToString().TrimEnd().Split(Environment.NewLine);
    }

    [Fact]
    public void A_table_that_fits_is_left_alone()
    {
        var table = new Table().AddColumn("Entity").AddColumn("State");
        table.AddRow("light.kitchen", "on");

        var lines = Render(table);

        Assert.Contains(lines, l => l.Contains("light.kitchen") && l.Contains("on"));
        Assert.DoesNotContain(lines, l => l.Contains('…'));
    }

    [Fact]
    public void Long_cells_are_cut_with_an_ellipsis_instead_of_wrapping()
    {
        var table = new Table().AddColumn("Level").AddColumn("Message");
        table.AddRow(
            "ERROR",
            Markup.Escape("[5454] Error handling message: Unknown error (unknown_error)")
        );

        var lines = Render(table);

        Assert.All(lines, l => Assert.True(l.Length <= ConsoleWidth, l));
        var row = Assert.Single(lines, l => l.Contains("ERROR"));
        Assert.Contains("│ [5454] Error handling messa… │", row);
        Assert.Equal(5, lines.Length);
    }

    [Fact]
    public void A_table_that_would_cut_a_column_too_narrow_becomes_a_list()
    {
        var table = new Table()
            .AddColumn("Entity ID")
            .AddColumn("Alias")
            .AddColumn("State")
            .AddColumn("Last Changed");
        table.AddRow(
            "automation.hallway_light_at_night",
            "Hallway light at night",
            "on",
            "12/21/2026 9:23 PM"
        );
        table.AddRow("automation.morning", "Morning", "off", "12/20/2026 7:00 AM");

        var lines = Render(table).Select(l => l.TrimEnd()).ToArray();

        Assert.DoesNotContain(lines, l => l.Contains('│') || l.Contains('…'));
        Assert.Equal("automation.hallway_light_at_night", lines[0]);
        Assert.Matches(@"^  Alias +Hallway light at night$", lines[1]);
        Assert.Matches(@"^  Last Changed +12/21/2026 9:23 PM$", lines[3]);
        Assert.Equal("", lines[4]);
        Assert.Equal("automation.morning", lines[5]);
    }

    [Fact]
    public void A_table_whose_cut_columns_stay_readable_stays_a_table()
    {
        var table = new Table().AddColumn("Entity ID").AddColumn("State");
        table.AddRow("sensor.living_room_temperature_average", "21.4");

        var lines = Render(table);

        Assert.Contains(lines, l => l.Contains("│ sensor.living_room_tempera") && l.Contains('…'));
    }

    [Fact]
    public void Each_line_of_a_multi_line_cell_is_cut_on_its_own()
    {
        var table = new Table().AddColumn("Key").AddColumn("Value");
        table.AddRow(
            "trigger",
            "state of binary_sensor.front_door_contact to on\nafter sunset with offset -00:30:00"
        );

        var lines = Render(table);

        Assert.All(lines, l => Assert.True(l.Length <= ConsoleWidth, l));
        Assert.Equal(2, lines.Count(l => l.Contains('…')));
    }

    [Fact]
    public void Shrink_takes_width_from_the_widest_columns_first_and_keeps_the_header()
    {
        var widths = TableFitter.Shrink(natural: [10, 50, 30], lower: [5, 7, 5], available: 60);

        Assert.Equal([10, 25, 25], widths);
    }

    [Theory]
    [InlineData(61, new[] { 10, 26, 25 })]
    [InlineData(59, new[] { 10, 25, 24 })]
    public void Shrink_uses_every_cell_when_the_cut_columns_cannot_share_it_evenly(
        int available,
        int[] expected
    ) =>
        Assert.Equal(
            expected,
            TableFitter.Shrink(natural: [10, 50, 30], lower: [5, 7, 5], available: available)
        );

    [Fact]
    public void Shrink_never_goes_below_the_lower_bound()
    {
        var widths = TableFitter.Shrink(natural: [20, 20], lower: [8, 8], available: 10);

        Assert.Equal([8, 8], widths);
    }
}
