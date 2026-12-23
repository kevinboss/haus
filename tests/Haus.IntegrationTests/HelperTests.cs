namespace Haus.IntegrationTests;

public sealed class HelperTests(HassFixture hass)
{
    public static TheoryData<string, string, string[]> Kinds =>
        new()
        {
            { "boolean", "input_boolean", ["--initial", "true"] },
            { "text", "input_text", ["--max", "20", "--mode", "password"] },
            { "number", "input_number", ["--min", "0", "--max", "10", "--step", "0.5"] },
            { "select", "input_select", ["--options", "red,green,blue", "--initial", "green"] },
            { "datetime", "input_datetime", ["--has-date", "--has-time"] },
            { "counter", "counter", ["--initial", "3", "--restore"] },
            { "timer", "timer", ["--duration", "5m"] },
        };

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Helper_goes_through_create_list_and_delete(
        string kind,
        string domain,
        string[] options
    )
    {
        var entityId = $"{domain}.lifecycle_{kind}";

        var created = await hass.SucceedsAsync([
            "helper",
            "create",
            kind,
            "--json",
            "--name",
            $"Lifecycle {kind}",
            "--object-id",
            $"lifecycle_{kind}",
            .. options,
        ]);
        Assert.Equal(entityId, created.Json.GetProperty("entity_id").GetString());

        var list = await hass.SucceedsAsync("helper", "list", "--porcelain");
        Assert.Contains(list.Lines, l =>
            l.StartsWith($"{entityId}\t{kind}\tLifecycle {kind}\t", StringComparison.Ordinal)
        );

        var deleted = await hass.SucceedsAsync("helper", "delete", entityId, "--json");
        Assert.Equal("deleted", deleted.Json.GetProperty("action").GetString());

        list = await hass.SucceedsAsync("helper", "list", "--porcelain");
        Assert.DoesNotContain(list.Lines, l =>
            l.StartsWith($"{entityId}\t", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task Helper_get_and_update_read_and_change_config()
    {
        const string entityId = "input_number.lifecycle_update";
        await hass.SucceedsAsync(
            "helper",
            "create",
            "number",
            "--name",
            "Lifecycle Update",
            "--object-id",
            "lifecycle_update",
            "--min",
            "0",
            "--max",
            "10"
        );
        try
        {
            var got = await hass.SucceedsAsync("helper", "get", entityId, "--json");
            Assert.Equal(10, got.Json.GetProperty("config").GetProperty("max").GetDouble());

            var updated = await hass.SucceedsAsync(
                "helper",
                "update",
                entityId,
                "--data",
                """{"max": 25}""",
                "--json"
            );
            Assert.Equal("updated", updated.Json.GetProperty("action").GetString());
            Assert.Equal(25, updated.Json.GetProperty("config").GetProperty("max").GetDouble());
        }
        finally
        {
            await hass.HausAsync("helper", "delete", entityId);
        }
    }
}
