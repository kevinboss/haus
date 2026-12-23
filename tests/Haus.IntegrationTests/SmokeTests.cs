namespace Haus.IntegrationTests;

public sealed class SmokeTests(HassFixture hass)
{
    public static TheoryData<string, string> Lists =>
        new()
        {
            { "area list", "AREA ID\tNAME\tFLOOR\tICON\tLABELS" },
            { "label list", "LABEL ID\tNAME\tCOLOR\tICON\tDESCRIPTION" },
            { "zone list", "ENTITY ID\tNAME\tLAT\tLNG\tRADIUS\tINSIDE\tEDITABLE" },
            { "entity list", "ENTITY ID\tNAME\tPLATFORM\tAREA\tSTATUS" },
            { "device list", "DEVICE ID\tNAME\tMANUFACTURER\tMODEL\tAREA\tSTATUS" },
            { "helper list", "ENTITY ID\tKIND\tNAME\tSTATE" },
            { "state list", "ENTITY ID\tSTATE\tLAST CHANGED" },
            { "service list", "DOMAIN\tSERVICES" },
            { "event list", "EVENT TYPE\tLISTENER COUNT" },
            { "automation list", "ENTITY ID\tALIAS\tSTATE\tLAST CHANGED" },
            { "script list", "ENTITY ID\tALIAS\tLAST TRIGGERED" },
            { "scene list", "ENTITY ID\tNAME\tTYPE\tENTITIES\tLAST ACTIVATED" },
            { "dashboard list", "URL PATH\tTITLE\tICON\tMODE\tSIDEBAR\tADMIN ONLY" },
            { "integration list", "ENTRY ID\tDOMAIN\tTITLE\tSTATE\tOPTIONS" },
            { "backup list", "BACKUP ID\tNAME\tDATE\tHA VERSION\tSIZE MB\tPROTECTED" },
            { "update list", "ENTITY ID\tTITLE\tINSTALLED\tLATEST\tSTATUS" },
            { "repair list", "DOMAIN\tISSUE ID\tTITLE\tSEVERITY\tFIXABLE\tIGNORED\tBREAKS IN" },
            { "statistics list", "STATISTIC ID\tNAME\tSOURCE\tUNIT\tTYPE" },
            { "statistics validate", "STATISTIC ID\tISSUE\tDETAILS" },
            { "logbook list", "WHEN\tENTITY ID\tNAME\tDOMAIN\tMESSAGE" },
            { "history get light.kitchen_lights", "WHEN\tSTATE" },
            { "log get", "WHEN\tLEVEL\tLOGGER\tCOUNT\tMESSAGE" },
        };

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task A_list_prints_a_table_json_and_porcelain(string command, string header)
    {
        var args = command.Split(' ');

        await hass.SucceedsAsync(args);

        var json = await hass.SucceedsAsync([.. args, "--json"]);
        _ = json.Json;

        var porcelain = await hass.SucceedsAsync([.. args, "--porcelain"]);
        Assert.Equal(header, porcelain.Header);
    }

    [Fact]
    public async Task Template_renders_through_home_assistant()
    {
        var json = await hass.SucceedsAsync("template", "render", "{{ 1 + 2 }}", "--json");
        Assert.Equal("3", json.Json.GetProperty("rendered").GetString());

        var porcelain = await hass.SucceedsAsync(
            "template",
            "render",
            "{{ 1 + 2 }}",
            "--porcelain"
        );
        Assert.Equal("3", porcelain.Out.Trim());
    }

    [Fact]
    public async Task Config_check_and_status_answer()
    {
        var check = await hass.SucceedsAsync("config", "check", "--json");
        Assert.Equal("valid", check.Json.GetProperty("result").GetString());

        var status = await hass.SucceedsAsync("status", "--json");
        Assert.Equal("API running.", status.Json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Repair_ignore_and_unignore_an_issue()
    {
        var ignored = await hass.SucceedsAsync(
            "repair",
            "ignore",
            "kitchen_sink",
            "bad_psu",
            "--json"
        );
        Assert.Equal("ignored", ignored.Json.GetProperty("action").GetString());
        Assert.Contains("ignored\tyes", await IssueAsync());

        await hass.SucceedsAsync("repair", "unignore", "kitchen_sink", "bad_psu");
        Assert.Contains("ignored\tno", await IssueAsync());
    }

    [Fact]
    public async Task Repair_fix_translates_the_reason_a_flow_ends_with()
    {
        var run = await hass.SucceedsAsync("repair", "fix", "kitchen_sink", "cold_tea", "--json");

        Assert.Equal("abort", run.Json.GetProperty("type").GetString());
        Assert.Equal("not_tea_time", run.Json.GetProperty("reason").GetString());
        Assert.Equal(
            "Cannot reheat the tea at this time",
            run.Json.GetProperty("description").GetString()
        );
    }

    private async Task<string[]> IssueAsync() =>
        (await hass.SucceedsAsync("repair", "get", "kitchen_sink", "bad_psu", "--porcelain")).Lines;
}
