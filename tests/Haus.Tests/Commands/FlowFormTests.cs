using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.Commands;

namespace Haus.Tests.Commands;

public sealed class FlowFormTests
{
    private const string LanStep = """
        [
          {"type":"string","name":"host","required":true,"default":"192.168.1.40"},
          {"selector":{"text":{"type":"password"}},"name":"pin","required":true,"default":"12345678"},
          {"type":"string","name":"access_code","required":true,"default":"abcd1234"},
          {"selector":{"boolean":{}},"name":"hide_members","required":true,"default":false,
           "description":{"suggested_value":true}},
          {"type":"integer","name":"cache_size","required":false,"optional":true,"default":100},
          {"type":"boolean","name":"update_key_info","required":true,"default":false},
          {"type":"expandable","name":"advanced","expanded":false,"schema":[
            {"type":"integer","name":"image_cache","required":false,"default":50},
            {"selector":{"boolean":{}},"name":"debug","required":false,"default":false}
          ]}
        ]
        """;

    private static IReadOnlyList<FlowField> Fields() =>
        FlowForm.Parse(JsonSerializer.Deserialize<JsonElement>(LanStep));

    [Fact]
    public void Parse_reads_the_type_from_type_or_the_selector_and_sections_with_their_fields()
    {
        var fields = Fields();

        Assert.Equal(
            [
                "host",
                "pin",
                "access_code",
                "hide_members",
                "cache_size",
                "update_key_info",
                "advanced",
            ],
            fields.Select(f => f.Name)
        );
        Assert.Equal("text", fields[1].Type);
        Assert.Equal("boolean", fields[3].Type);
        Assert.True(fields[6].IsSection);
        Assert.Equal(["image_cache", "debug"], fields[6].Fields.Select(f => f.Name));
    }

    [Fact]
    public void Suggested_value_is_the_current_value_over_default()
    {
        Assert.Equal("true", Fields()[3].Current!.ToJsonString());
    }

    [Fact]
    public void Fill_keeps_the_given_values_and_takes_current_ones_for_the_rest_also_in_sections()
    {
        var input = JsonNode.Parse("""{"cache_size":5,"advanced":{"debug":true}}""")!.AsObject();

        var filled = FlowForm.Fill(Fields(), input);

        Assert.Empty(filled.UnknownFields);
        Assert.Equal(
            """{"host":"192.168.1.40","pin":"12345678","access_code":"abcd1234","hide_members":true,"cache_size":5,"update_key_info":false,"advanced":{"image_cache":50,"debug":true}}""",
            filled.Values.ToJsonString()
        );
    }

    [Fact]
    public void Fill_reports_names_the_step_has_no_field_for()
    {
        var input = JsonNode.Parse("""{"cache":5,"advanced":{"img_cache":1}}""")!.AsObject();

        var filled = FlowForm.Fill(Fields(), input);

        Assert.Equal(["advanced.img_cache", "cache"], filled.UnknownFields.Order());
    }

    [Fact]
    public void A_section_field_given_with_a_dot_is_told_how_to_nest_it() =>
        Assert.Equal(
            """Step 'lan' has no field advanced.debug. Fields in a section go inside it: {"advanced": {"debug": ...}}.""",
            FlowForm.UnknownFields("lan", Fields(), ["advanced.debug"])
        );

    [Fact]
    public void Other_unknown_names_get_the_fields_with_each_section_grouped() =>
        Assert.Equal(
            "Step 'lan' has no field cache. Its fields: host, pin, access_code, hide_members, "
                + "cache_size, update_key_info, advanced (image_cache, debug).",
            FlowForm.UnknownFields("lan", Fields(), ["cache"])
        );

    [Fact]
    public void The_data_example_shows_the_nesting_of_a_section() =>
        Assert.Equal("""{"advanced": {"image_cache": ...}}""", FlowForm.DataExample(Fields()));

    [Fact]
    public void The_data_example_for_a_step_without_fields_is_an_empty_object() =>
        Assert.Equal("{}", FlowForm.DataExample([]));

    [Fact]
    public void The_data_example_without_a_section_is_a_placeholder() =>
        Assert.Equal("{...}", FlowForm.DataExample(Fields().Where(f => !f.IsSection).ToList()));

    [Fact]
    public void The_data_example_includes_required_fields_without_defaults()
    {
        var schema = JsonDocument.Parse(
            """
            [
              {"name": "name", "type": "string", "required": true},
              {"name": "state", "type": "string", "required": true},
              {"name": "additional_options", "type": "expandable", "schema": [
                {"name": "availability", "type": "string", "optional": true}
              ]}
            ]
            """
        );
        Assert.Equal(
            """{"name": ..., "state": ..., "additional_options": {"availability": ...}}""",
            FlowForm.DataExample(FlowForm.Parse(schema.RootElement))
        );
    }

    [Fact]
    public void Display_masks_password_fields_and_secret_names_but_only_their_strings()
    {
        var shown = FlowForm
            .Flatten(Fields())
            .ToDictionary(f => f.Name, f => FlowForm.Display(f.Field));

        Assert.Equal("192.168.1.40", shown["host"]);
        Assert.Equal(FlowForm.Masked, shown["pin"]);
        Assert.Equal(FlowForm.Masked, shown["access_code"]);
        Assert.Equal("false", shown["update_key_info"]);
        Assert.Equal("50", shown["advanced.image_cache"]);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("admin_passwd")]
    [InlineData("token")]
    [InlineData("client_secret")]
    [InlineData("pin")]
    [InlineData("api_key")]
    [InlineData("cloud_access_key")]
    [InlineData("private_key_path")]
    [InlineData("auth_key")]
    [InlineData("access_code")]
    [InlineData("auth_code")]
    public void Secret_names_are_recognised(string name)
    {
        Assert.True(FlowForm.IsSecretName(name));
    }

    [Theory]
    [InlineData("email")]
    [InlineData("key")]
    [InlineData("code")]
    [InlineData("country_code")]
    [InlineData("device_key")]
    [InlineData("update_key_info")]
    [InlineData("ping_interval")]
    [InlineData("tokens_per_minute")]
    public void Ordinary_names_are_shown(string name)
    {
        Assert.False(FlowForm.IsSecretName(name));
    }

    [Fact]
    public void Mask_secrets_rewrites_only_secret_strings_in_the_json_schema()
    {
        var masked = FlowForm.MaskSecrets(JsonSerializer.Deserialize<JsonElement>(LanStep))!.Value;
        var text = masked.GetRawText();

        Assert.DoesNotContain("12345678", text);
        Assert.DoesNotContain("abcd1234", text);
        Assert.Contains("192.168.1.40", text);
        Assert.Equal(
            JsonValueKind.False,
            masked
                .EnumerateArray()
                .Single(f => f.GetProperty("name").GetString() == "update_key_info")
                .GetProperty("default")
                .ValueKind
        );
    }

    private static FlowField Only(string json) =>
        FlowForm.Parse(JsonSerializer.Deserialize<JsonElement>($"[{json}]"))[0];

    [Fact]
    public void A_constant_field_is_filled_with_its_fixed_value()
    {
        var field = Only(
            """{"type":"constant","value":"Constant Value","name":"constant","required":true}"""
        );

        var filled = FlowForm.Fill([field], null);

        Assert.Equal("""{"constant":"Constant Value"}""", filled.Values.ToJsonString());
    }

    [Theory]
    [InlineData(
        """{"type":"select","name":"m","options":[["lan","LAN"],["cloud","Cloud"]]}""",
        false
    )]
    [InlineData(
        """{"type":"multi_select","name":"m","options":{"lan":"LAN","cloud":"Cloud"}}""",
        true
    )]
    [InlineData(
        """{"name":"m","selector":{"select":{"options":[{"value":"lan","label":"LAN"},{"value":"cloud","label":"Cloud"}],"multiple":true}}}""",
        true
    )]
    public void Choices_come_from_select_options_in_each_of_their_shapes(string json, bool multiple)
    {
        var field = Only(json);

        Assert.Equal(
            [new FlowChoice("lan", "LAN"), new FlowChoice("cloud", "Cloud")],
            field.Choices
        );
        Assert.Equal(multiple, field.Multiple);
    }

    [Theory]
    [InlineData("""{"type":"integer","name":"n","default":15}""", "20", "20")]
    [InlineData("""{"type":"integer","name":"n"}""", "lots", null)]
    [InlineData("""{"type":"string","name":"s","default":"a"}""", "42", "\"42\"")]
    [InlineData(
        """{"name":"e","selector":{"entity":{}},"default":["light.a"]}""",
        """["light.b"]""",
        """["light.b"]"""
    )]
    [InlineData("""{"name":"t","selector":{"text":{}}}""", "{not json", "\"{not json\"")]
    public void An_answer_is_json_for_number_and_non_string_fields_and_text_otherwise(
        string json,
        string answer,
        string? expected
    ) => Assert.Equal(expected, FlowPrompt.Answer(Only(json), answer)?.ToJsonString());
}
