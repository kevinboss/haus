using System.Text.Json;
using Haus.Commands.Statistics;
using Haus.HassClient;

namespace Haus.Tests.Commands;

public sealed class StatisticsCommandTests
{
    private static readonly string[] Known =
    [
        "sensor.a1_mini_bed_temperature",
        "sensor.a1_mini_nozzle_temperature",
        "sensor.kitchen_temperature",
        "wwz_energy:consumption",
    ];

    [Fact]
    public void Select_expands_globs_against_the_known_statistics()
    {
        var selection = StatisticsClearCommand.Select(["sensor.a1_mini_*"], Known, []);

        Assert.Equal(
            ["sensor.a1_mini_bed_temperature", "sensor.a1_mini_nozzle_temperature"],
            selection.StatisticIds
        );
        Assert.Empty(selection.Unmatched);
    }

    [Fact]
    public void Select_takes_exact_IDs_and_merges_the_orphaned_ones_without_duplicates()
    {
        var selection = StatisticsClearCommand.Select(
            ["wwz_energy:consumption", "sensor.a1_mini_bed_temperatur?"],
            Known,
            ["sensor.a1_mini_bed_temperature", "sensor.rodret_battery"]
        );

        Assert.Equal(
            ["sensor.a1_mini_bed_temperature", "sensor.rodret_battery", "wwz_energy:consumption"],
            selection.StatisticIds
        );
    }

    [Fact]
    public void Select_reports_IDs_and_globs_that_match_nothing()
    {
        var selection = StatisticsClearCommand.Select(
            ["sensor.kitchen", "light.*", "sensor.kitchen_temperature"],
            Known,
            []
        );

        Assert.Equal(["sensor.kitchen", "light.*"], selection.Unmatched);
        Assert.Equal(["sensor.kitchen_temperature"], selection.StatisticIds);
    }

    [Fact]
    public void A_dot_in_a_glob_is_a_literal_dot()
    {
        var selection = StatisticsClearCommand.Select(["sensor.kitchen*"], ["sensorXkitchen"], []);

        Assert.Equal(["sensor.kitchen*"], selection.Unmatched);
    }

    [Theory]
    [InlineData("no_state", """{"statistic_id":"sensor.x"}""", "the entity no longer exists")]
    [InlineData(
        "units_changed",
        """{"statistic_id":"sensor.x","state_unit":"W","metadata_unit":"kW","supported_unit":null}""",
        "the unit changed, state_unit: W, metadata_unit: kW, supported_unit: none"
    )]
    [InlineData("future_issue", """{"statistic_id":"sensor.x","reason":"new"}""", "reason: new")]
    public void Validate_details_explain_the_issue_and_list_its_data(
        string type,
        string data,
        string expected
    ) =>
        Assert.Equal(
            expected,
            StatisticsValidateCommand.Details(
                new StatisticsIssue(type, JsonSerializer.Deserialize<JsonElement>(data))
            )
        );

    [Theory]
    [InlineData(1, "This deletes the history of 1 statistic for good. Pass --yes to clear it.")]
    [InlineData(3, "This deletes the history of 3 statistics for good. Pass --yes to clear them.")]
    public void Clear_without_yes_refers_to_the_statistics_by_their_number(
        int count,
        string expected
    ) => Assert.Equal(expected, StatisticsClearCommand.NeedsYes(count));
}
