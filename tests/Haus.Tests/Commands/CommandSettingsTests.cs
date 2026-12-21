using Haus.Commands;
using Haus.Commands.Dashboard;
using Haus.Commands.Entity;
using Haus.Commands.Hass;
using Haus.Commands.Helper;
using Haus.Commands.Log;
using Haus.Commands.Service;
using Haus.Commands.Zone;

namespace Haus.Tests.Commands;

public sealed class CommandSettingsTests
{
    [Fact]
    public void Restart_waits_as_long_as_wait_says()
    {
        var settings = new HassRestartCommand.Settings { Waits = true, WaitDuration = "90s" };

        Assert.Equal(TimeSpan.FromSeconds(90), settings.WaitTimeout);
    }

    [Fact]
    public void Restart_waits_five_minutes_when_wait_has_no_duration()
    {
        Assert.Equal(
            TimeSpan.FromMinutes(5),
            new HassRestartCommand.Settings { Waits = true }.WaitTimeout
        );
    }

    [Fact]
    public void Service_call_splits_the_service_at_the_first_dot()
    {
        var settings = new ServiceCallCommand.Settings { Service = "light.turn_on" };

        Assert.Null(settings.Validate());
        Assert.Equal("light", settings.Domain);
        Assert.Equal("turn_on", settings.ServiceName);
    }

    [Theory]
    [InlineData("turn_on")]
    [InlineData(".turn_on")]
    [InlineData("light.")]
    [InlineData("")]
    public void Service_call_rejects_a_service_without_domain_or_name(string service)
    {
        var result = new ServiceCallCommand.Settings { Service = service }.Validate();

        Assert.Equal("Service must be in domain.service format (e.g. light.turn_on).", result);
    }

    [Fact]
    public void Service_call_rejects_data_that_is_not_json()
    {
        var result = new ServiceCallCommand.Settings
        {
            Service = "light.turn_on",
            Data = "{brightness: 120}",
        }.Validate();

        Assert.Equal("--data must be valid JSON.", result);
    }

    [Theory]
    [InlineData("light.kitchen", "light.kitchen_ceiling")]
    [InlineData("sensor.temp", "sensor.temp_2")]
    public void Entity_rename_id_accepts_a_new_id_in_the_same_domain(string oldId, string newId)
    {
        var result = Rename(oldId, newId).Validate();

        Assert.Null(result);
    }

    [Theory]
    [InlineData("kitchen")]
    [InlineData("light.")]
    [InlineData(".kitchen")]
    [InlineData("light.Kitchen")]
    [InlineData("light.kitchen-ceiling")]
    [InlineData("light.kitchen.ceiling")]
    [InlineData("light.kitchen ceiling")]
    [InlineData("light.küche")]
    [InlineData("light.kitchen\n")]
    public void Entity_rename_id_rejects_a_malformed_new_id(string newId)
    {
        var result = Rename("light.kitchen", newId).Validate();

        Assert.NotNull(result);
        Assert.StartsWith($"'{newId}' is not a valid entity ID.", result);
    }

    [Fact]
    public void Entity_rename_id_rejects_a_change_of_domain()
    {
        var result = Rename("light.kitchen", "switch.kitchen").Validate();

        Assert.Equal("Domain prefix must match: cannot rename light.* to switch.*.", result);
    }

    private const string NotAZone =
        "light.bed_light is not a zone. Run `haus zone list` to see them.";

    [Fact]
    public void Zone_get_and_update_refuse_an_entity_of_another_domain()
    {
        Assert.Equal(
            NotAZone,
            new ZoneGetCommand.Settings { ZoneId = "light.bed_light" }.Validate()
        );
        Assert.Equal(
            NotAZone,
            new ZoneUpdateCommand.Settings { ZoneId = "light.bed_light", Radius = 50 }.Validate()
        );
    }

    [Theory]
    [InlineData("zone.home")]
    [InlineData("home")]
    public void Zone_get_takes_a_zone_with_or_without_its_domain(string zoneId) =>
        Assert.Null(new ZoneGetCommand.Settings { ZoneId = zoneId }.Validate());

    [Fact]
    public void Zone_update_needs_at_least_one_field()
    {
        var result = new ZoneUpdateCommand.Settings { ZoneId = "zone.work" }.Validate();

        Assert.NotNull(result);
        Assert.StartsWith("Provide at least one field to update", result);
    }

    [Fact]
    public void Zone_update_rejects_a_full_body_combined_with_single_fields()
    {
        var result = new ZoneUpdateCommand.Settings
        {
            ZoneId = "zone.work",
            Data = """{"name":"Work"}""",
            Radius = 100,
        }.Validate();

        Assert.NotNull(result);
        Assert.StartsWith("--data/--from-file cannot be combined with partial flags", result);
    }

    [Fact]
    public void Zone_update_rejects_passive_together_with_active()
    {
        var result = new ZoneUpdateCommand.Settings
        {
            ZoneId = "zone.work",
            Passive = true,
            Active = true,
        }.Validate();

        Assert.Equal("Cannot pass both --passive and --active.", result);
    }

    [Theory]
    [InlineData(0.0, null, null, "--radius must be positive.")]
    [InlineData(-5.0, null, null, "--radius must be positive.")]
    [InlineData(null, 90.5, null, "--lat must be between -90 and 90.")]
    [InlineData(null, -91.0, null, "--lat must be between -90 and 90.")]
    [InlineData(null, null, 180.5, "--lng must be between -180 and 180.")]
    public void Zone_update_rejects_values_out_of_range(
        double? radius,
        double? latitude,
        double? longitude,
        string expectedMessage
    )
    {
        var result = new ZoneUpdateCommand.Settings
        {
            ZoneId = "zone.work",
            Radius = radius,
            Latitude = latitude,
            Longitude = longitude,
        }.Validate();

        Assert.Equal(expectedMessage, result);
    }

    [Fact]
    public void Zone_update_accepts_coordinates_on_the_limits()
    {
        var result = new ZoneUpdateCommand.Settings
        {
            ZoneId = "zone.work",
            Latitude = -90,
            Longitude = 180,
            Radius = 0.5,
        }.Validate();

        Assert.Null(result);
    }

    [Fact]
    public void Json_input_is_required_from_exactly_one_source()
    {
        Assert.Equal(
            "Provide --data <JSON> or --from-file <PATH> (use --from-file=- for stdin).",
            JsonInput.ValidateRequired(null, null)
        );
        Assert.Equal(
            "--data and --from-file are mutually exclusive.",
            JsonInput.ValidateRequired("{}", "config.json")
        );
        Assert.Null(JsonInput.ValidateRequired("""{"alias":"x"}""", null));
        Assert.Null(JsonInput.ValidateRequired(null, "-"));
    }

    [Fact]
    public void Text_input_reports_a_missing_file_by_its_path()
    {
        var path = Path.Combine(Path.GetTempPath(), $"haus-tests-{Guid.NewGuid():N}.json");

        var ex = Assert.Throws<FileNotFoundException>(() => TextInput.Resolve(null, path));

        Assert.Equal($"--from-file path not found: {path}", ex.Message);
        Assert.Equal("inline", TextInput.Resolve("inline", path));
        Assert.Null(TextInput.Resolve(null, null));
    }

    [Fact]
    public void Timer_accepts_a_valid_duration()
    {
        Assert.Null(Timer("5m").Validate());
    }

    [Theory]
    [InlineData("5", "Duration '5' must end with s/m/h/d (e.g. 30m, 2h, 1d).")]
    [InlineData("NaNs", "Duration 'NaNs' has an invalid number.")]
    [InlineData("100000d", "Duration '100000d' is too long for a timer.")]
    public void Timer_rejects_a_duration_it_cannot_send(string duration, string expectedMessage)
    {
        var result = Timer(duration).Validate();

        Assert.Equal(expectedMessage, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Log_rejects_a_limit_below_one(int limit)
    {
        Assert.Equal(
            "--limit must be positive.",
            new LogCommand.Settings { Limit = limit }.Validate()
        );
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(5, 5)]
    public void Number_helper_rejects_a_max_not_above_min(double min, double max)
    {
        var error = new HelperCreateNumberCommand.Settings
        {
            Name = "Volume",
            Min = min,
            Max = max,
        }.Validate();

        Assert.Equal("--max must be greater than --min.", error);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Number_helper_rejects_an_initial_value_outside_its_range(double initial)
    {
        var error = new HelperCreateNumberCommand.Settings
        {
            Name = "Volume",
            Min = 0,
            Max = 10,
            Initial = initial,
        }.Validate();

        Assert.Equal("--initial must lie between --min and --max.", error);
    }

    [Theory]
    [InlineData(5, null, null, null)]
    [InlineData(5, 0, 10, null)]
    [InlineData(-1, 0, null, "--initial must lie between --min and --max.")]
    [InlineData(11, null, 10, "--initial must lie between --min and --max.")]
    public void Counter_checks_its_initial_value_against_the_bounds_it_has(
        int initial,
        int? min,
        int? max,
        string? expected
    ) =>
        Assert.Equal(
            expected,
            new HelperCreateCounterCommand.Settings
            {
                Name = "Visits",
                Initial = initial,
                Min = min,
                Max = max,
            }.Validate()
        );

    private static HelperCreateTimerCommand.Settings Timer(string duration) =>
        new() { Name = "Tea", Duration = duration };

    [Theory]
    [InlineData("show", true)]
    [InlineData("hide", false)]
    [InlineData(null, null)]
    public void Dashboard_sidebar_changes_only_when_given(string? sidebar, bool? shows)
    {
        Assert.Equal(shows, DashboardAccess.ShowsInSidebar(sidebar));
    }

    [Theory]
    [InlineData("admin", true)]
    [InlineData("everyone", false)]
    [InlineData(null, null)]
    public void Dashboard_access_changes_only_when_given(string? access, bool? adminOnly)
    {
        Assert.Equal(adminOnly, DashboardAccess.RequiresAdmin(access));
    }

    private static EntityRenameIdCommand.Settings Rename(string oldId, string newId) =>
        new() { OldEntityId = oldId, NewEntityId = newId };
}
