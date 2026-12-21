namespace Haus.IntegrationTests;

public sealed class DashboardTests(HassFixture hass)
{
    [Fact]
    public async Task The_default_dashboard_works_before_and_after_its_config_is_saved()
    {
        var list = await hass.HausAsync("dashboard", "list", "--porcelain");
        Assert.Contains(
            "lovelace\tOverview\tmdi:view-dashboard\tauto-gen",
            list.Out,
            StringComparison.Ordinal
        );

        var get = await hass.HausAsync("dashboard", "get", "lovelace");
        Assert.True(get.ExitCode == ExitCodes.Success, get.ToString());
        Assert.Contains("has no saved config", get.Text, StringComparison.Ordinal);

        var unsaved = await hass.HausAsync("dashboard", "config", "get", "lovelace");
        Assert.True(unsaved.ExitCode == ExitCodes.Failure, unsaved.ToString());
        Assert.Contains(
            "Save a config with `haus dashboard config save lovelace --from-file <PATH>`.",
            unsaved.Text,
            StringComparison.Ordinal
        );

        var save = await hass.HausAsync(
            "dashboard",
            "config",
            "save",
            "lovelace",
            "--data",
            """{"views":[{"title":"Home","cards":[]}]}"""
        );
        Assert.True(save.ExitCode == ExitCodes.Success, save.ToString());

        var saved = await hass.HausAsync("dashboard", "config", "get", "lovelace", "--porcelain");
        Assert.True(saved.ExitCode == ExitCodes.Success, saved.ToString());
        Assert.Contains("0\tHome", saved.Out, StringComparison.Ordinal);

        var listAfter = await hass.HausAsync("dashboard", "list", "--porcelain");
        Assert.Contains(
            "lovelace\tOverview\tmdi:view-dashboard\tstorage",
            listAfter.Out,
            StringComparison.Ordinal
        );

        var update = await hass.HausAsync("dashboard", "update", "lovelace", "--title", "Home");
        Assert.True(update.ExitCode == ExitCodes.Failure, update.ToString());
        Assert.Contains("then run `haus hass restart`", update.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sidebar_and_access_options_set_both_ways()
    {
        var create = await hass.HausAsync(
            "dashboard",
            "create",
            "--url-path",
            "access-test",
            "--title",
            "Access",
            "--sidebar",
            "hide",
            "--access",
            "admin"
        );
        Assert.True(create.ExitCode == ExitCodes.Success, create.ToString());
        var created = await hass.HausAsync("dashboard", "list", "--porcelain");
        Assert.Contains(
            "access-test\tAccess\t\tstorage\tno\tyes",
            created.Out,
            StringComparison.Ordinal
        );

        var update = await hass.HausAsync(
            "dashboard",
            "update",
            "access-test",
            "--sidebar",
            "show",
            "--access",
            "everyone"
        );
        Assert.True(update.ExitCode == ExitCodes.Success, update.ToString());
        var updated = await hass.HausAsync("dashboard", "list", "--porcelain");
        Assert.Contains(
            "access-test\tAccess\t\tstorage\tyes\tno",
            updated.Out,
            StringComparison.Ordinal
        );

        var bad = await hass.HausAsync(
            "dashboard",
            "create",
            "--url-path",
            "access-bad",
            "--title",
            "Bad",
            "--sidebar",
            "maybe"
        );
        Assert.True(bad.ExitCode == ExitCodes.InvalidSettings, bad.ToString());

        var delete = await hass.HausAsync("dashboard", "delete", "access-test");
        Assert.True(delete.ExitCode == ExitCodes.Success, delete.ToString());
    }

    [Fact]
    public async Task An_unknown_dashboard_points_at_the_list()
    {
        var run = await hass.HausAsync("dashboard", "config", "get", "no-such-dashboard");

        Assert.True(run.ExitCode == ExitCodes.Failure, run.ToString());
        Assert.Contains(
            "No dashboard with url_path 'no-such-dashboard'. Run `haus dashboard list` to see them.",
            run.Text,
            StringComparison.Ordinal
        );
    }
}
