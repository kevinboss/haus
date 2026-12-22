using System.Text.Json;
using System.Text.Json.Nodes;
using Haus.Commands.Integration;
using Haus.HassClient;
using Haus.Output;
using Haus.Tests.HassClient;

namespace Haus.Tests.Commands;

public sealed class FlowWalkerTests
{
    private const string InitFields = """
        [{"type":"select","name":"printer_mode","required":true,"default":"lan"}]
        """;
    private const string LanFields = """
        [{"type":"string","name":"host","required":true,"default":"192.168.1.40"},
         {"type":"integer","name":"cache_size","required":false,"default":100}]
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record JsonOutput(bool Json = true, bool Porcelain = false) : IOutputSettings;

    private static readonly IOutputSettings Output = new JsonOutput();

    private static OptionsFlowStep Step(
        string type,
        string? stepId = null,
        string? fields = null,
        bool? lastStep = null,
        string? errors = null,
        string? menu = null
    ) =>
        new(
            FlowId: "f1",
            Handler: null,
            Type: type,
            StepId: stepId,
            DataSchema: fields is null ? null : JsonSerializer.Deserialize<JsonElement>(fields),
            Errors: errors is null ? null : JsonSerializer.Deserialize<JsonElement>(errors),
            DescriptionPlaceholders: null,
            LastStep: lastStep,
            Title: null,
            Data: null,
            Description: null,
            Reason: null,
            MenuOptions: menu is null ? null : JsonSerializer.Deserialize<JsonElement>(menu)
        );

    private sealed class FakeFlow(params OptionsFlowStep[] steps)
    {
        private readonly Queue<OptionsFlowStep> _next = new(steps.Skip(1));
        public List<string> Submitted { get; } = [];
        public int Aborts { get; private set; }

        public IIntegrationClient Client() =>
            InterfaceFake<IIntegrationClient>.Create(
                new()
                {
                    [nameof(IIntegrationClient.InitOptionsAsync)] = _ => Task.FromResult(steps[0]),
                    [nameof(IIntegrationClient.ConfigureOptionsAsync)] = args =>
                    {
                        Submitted.Add(JsonSerializer.Serialize(args[1]));
                        return Task.FromResult(_next.Dequeue());
                    },
                    [nameof(IIntegrationClient.AbortOptionsAsync)] = _ =>
                    {
                        Aborts++;
                        return Task.CompletedTask;
                    },
                }
            );
    }

    private static StepInputs Inputs(string? first = null, params string[] byStep) =>
        StepInputs.Parse(first, byStep);

    [Fact]
    public async Task Submit_walks_every_step_and_fills_in_the_current_values()
    {
        var flow = new FakeFlow(
            Step("form", "init", InitFields, lastStep: false),
            Step("form", "Lan", LanFields, lastStep: true),
            Step("create_entry")
        );

        var walk = await FlowWalker
            .ForOptions(flow.Client(), Output)
            .SubmitAsync("e1", Inputs(null, """Lan={"cache_size":5}"""), Ct);

        Assert.Equal("create_entry", walk.Step.Type);
        Assert.Equal(["init", "Lan"], walk.Steps);
        Assert.Equal(
            ["""{"printer_mode":"lan"}""", """{"host":"192.168.1.40","cache_size":5}"""],
            flow.Submitted
        );
        Assert.Equal(0, flow.Aborts);
    }

    [Fact]
    public async Task A_step_that_comes_back_with_errors_is_returned_and_the_flow_closed()
    {
        var flow = new FakeFlow(
            Step("form", "init", InitFields),
            Step("form", "init", InitFields, errors: """{"printer_mode":"invalid"}""")
        );

        var walk = await FlowWalker
            .ForOptions(flow.Client(), Output)
            .SubmitAsync("e1", Inputs(), Ct);

        Assert.Equal("init", walk.Step.StepId);
        Assert.NotNull(walk.Step.Errors);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task Ask_asks_again_for_a_rejected_step_and_shows_it_the_errors()
    {
        var flow = new FakeFlow(
            Step("form", "init", InitFields),
            Step("form", "init", InitFields, errors: """{"printer_mode":"invalid"}"""),
            Step("create_entry")
        );
        var asked = new List<OptionsFlowStep>();

        var walk = await FlowWalker
            .ForOptions(flow.Client(), Output)
            .AskAsync(
                "e1",
                (step, _) =>
                {
                    asked.Add(step);
                    return Task.FromResult(new JsonObject { ["printer_mode"] = "cloud" });
                },
                Ct
            );

        Assert.Equal("create_entry", walk.Step.Type);
        Assert.Equal(2, asked.Count);
        Assert.NotNull(asked[1].Errors);
        Assert.Equal(["init"], walk.Steps);
        Assert.Equal(0, flow.Aborts);
    }

    [Fact]
    public async Task Start_and_continue_leave_the_flow_open()
    {
        var flow = new FakeFlow(
            Step("form", "init", InitFields, lastStep: false),
            Step("form", "Lan", LanFields)
        );
        var walker = FlowWalker.ForOptions(flow.Client(), Output);

        var first = await walker.StartAsync("e1", Ct);
        var next = await walker.ContinueAsync(first, [], Ct);

        Assert.Equal("Lan", next.StepId);
        Assert.Equal(["""{"printer_mode":"lan"}"""], flow.Submitted);
        Assert.Equal(0, flow.Aborts);
    }

    [Fact]
    public async Task Input_the_schema_refuses_with_http_400_comes_back_as_the_step_with_its_errors()
    {
        var client = InterfaceFake<IIntegrationClient>.Create(
            new()
            {
                [nameof(IIntegrationClient.ConfigureOptionsAsync)] = _ =>
                    Task.FromException<OptionsFlowStep>(
                        new HassApiException(
                            System.Net.HttpStatusCode.BadRequest,
                            """{"errors":{"cache_size":"expected int"}}"""
                        )
                    ),
            }
        );

        var next = await FlowWalker
            .ForOptions(client, Output)
            .ContinueAsync(
                Step("form", "Lan", LanFields),
                new JsonObject { ["cache_size"] = "lots" },
                Ct
            );

        Assert.Equal("Lan", next.StepId);
        Assert.Equal("""{"cache_size":"expected int"}""", next.Errors?.GetRawText());
    }

    [Fact]
    public async Task A_menu_needs_a_choice_and_the_error_lists_the_options()
    {
        var flow = new FakeFlow(Step("menu", "pick_firmware", menu: """["zigbee","thread"]"""));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FlowWalker.ForOptions(flow.Client(), Output).SubmitAsync("e1", Inputs(), Ct)
        );

        Assert.Contains("Options: zigbee, thread", ex.Message);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task A_menu_choice_is_submitted_as_next_step_id()
    {
        var flow = new FakeFlow(
            Step("menu", "pick_firmware", menu: """["zigbee","thread"]"""),
            Step("create_entry")
        );

        await FlowWalker
            .ForOptions(flow.Client(), Output)
            .SubmitAsync("e1", Inputs(null, """pick_firmware={"next_step_id":"thread"}"""), Ct);

        Assert.Equal(["""{"next_step_id":"thread"}"""], flow.Submitted);
    }

    [Fact]
    public async Task An_unknown_field_is_an_error_that_lists_the_step_fields()
    {
        var flow = new FakeFlow(Step("form", "init", InitFields));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FlowWalker
                .ForOptions(flow.Client(), Output)
                .SubmitAsync("e1", Inputs("""{"mode":"lan"}"""), Ct)
        );

        Assert.Contains("no field mode", ex.Message);
        Assert.Contains("Its fields: printer_mode", ex.Message);
        Assert.Empty(flow.Submitted);
    }

    [Fact]
    public async Task Data_and_step_data_for_the_first_step_together_are_an_error()
    {
        var flow = new FakeFlow(Step("form", "init", InitFields));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FlowWalker
                .ForOptions(flow.Client(), Output)
                .SubmitAsync(
                    "e1",
                    Inputs("""{"printer_mode":"lan"}""", """init={"printer_mode":"cloud"}"""),
                    Ct
                )
        );
    }

    private const string Menu = """["Lan","done"]""";

    private static FakeFlow LoopingMenu() =>
        new(
            Step("menu", "init", menu: Menu),
            Step("form", "Lan", LanFields),
            Step("menu", "init", menu: Menu),
            Step("create_entry")
        );

    [Fact]
    public async Task A_step_visited_again_takes_its_next_input()
    {
        var flow = LoopingMenu();

        var walk = await FlowWalker
            .ForOptions(flow.Client(), Output)
            .SubmitAsync(
                "e1",
                Inputs(
                    null,
                    """init={"next_step_id":"Lan"}""",
                    """Lan={"cache_size":5}""",
                    """init={"next_step_id":"done"}"""
                ),
                Ct
            );

        Assert.Equal("create_entry", walk.Step.Type);
        Assert.Equal(["init", "Lan", "init"], walk.Steps);
        Assert.Equal(
            [
                """{"next_step_id":"Lan"}""",
                """{"host":"192.168.1.40","cache_size":5}""",
                """{"next_step_id":"done"}""",
            ],
            flow.Submitted
        );
        Assert.Empty(walk.Unused);
    }

    [Fact]
    public async Task A_step_that_comes_back_with_no_input_left_stops_the_flow()
    {
        var flow = LoopingMenu();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FlowWalker
                .ForOptions(flow.Client(), Output)
                .SubmitAsync("e1", Inputs(null, """init={"next_step_id":"Lan"}"""), Ct)
        );

        Assert.Equal(
            "The flow reached step 'init' for visit 2, but it was given only one input. "
                + "Nothing was saved. Pass --step-data init='{...}' once for each visit, in order.",
            ex.Message
        );
        Assert.Equal(2, flow.Submitted.Count);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task Input_the_flow_did_not_use_is_counted_by_step()
    {
        var flow = new FakeFlow(Step("form", "init", InitFields), Step("create_entry"));

        var walk = await FlowWalker
            .ForOptions(flow.Client(), Output)
            .SubmitAsync(
                "e1",
                Inputs(
                    null,
                    """init={"printer_mode":"lan"}""",
                    """init={"printer_mode":"cloud"}""",
                    """Lan={"cache_size":5}"""
                ),
                Ct
            );

        Assert.Equal([new UnusedInput("init", 1), new UnusedInput("Lan", 1)], walk.Unused);
    }

    [Theory]
    [InlineData("""Lan={"cache_size":5}""", null)]
    [InlineData("""={"a":1}""", "must look like")]
    [InlineData(
        "Lan=[1,2]",
        """--step-data for 'Lan' must be a JSON object, like {"key": "value"}."""
    )]
    [InlineData("Lan={oops", "not valid JSON")]
    public void Step_data_must_be_a_step_id_and_a_json_object(string item, string? error)
    {
        var message = StepInputs.Validate([item]);

        if (error is null)
            Assert.Null(message);
        else
            Assert.Contains(error, message);
    }

    [Fact]
    public async Task ForConfig_walks_a_menu_then_form_config_flow()
    {
        var steps = new Queue<OptionsFlowStep>([
            Step("form", "sensor", """[{"type":"string","name":"name","required":true}]"""),
            Step("create_entry"),
        ]);
        var started = new List<string>();
        var submitted = new List<string>();
        var client = InterfaceFake<IIntegrationClient>.Create(
            new()
            {
                [nameof(IIntegrationClient.StartFlowAsync)] = args =>
                {
                    started.Add((string)args[0]!);
                    return Task.FromResult(
                        Step("menu", "user", menu: """["sensor","binary_sensor"]""")
                    );
                },
                [nameof(IIntegrationClient.SubmitFlowAsync)] = args =>
                {
                    submitted.Add(JsonSerializer.Serialize(args[1]));
                    return Task.FromResult(steps.Dequeue());
                },
            }
        );

        var walk = await FlowWalker
            .ForConfig(client, Output)
            .SubmitAsync(
                "template",
                Inputs("""{"next_step_id":"sensor"}""", """sensor={"name":"Battery (NiMH)"}"""),
                Ct
            );

        Assert.Equal(["template"], started);
        Assert.Equal("create_entry", walk.Step.Type);
        Assert.Equal(["user", "sensor"], walk.Steps);
        Assert.Equal(["""{"next_step_id":"sensor"}""", """{"name":"Battery (NiMH)"}"""], submitted);
    }

    [Fact]
    public async Task FirstStep_aborts_an_external_step()
    {
        var aborts = 0;
        var client = InterfaceFake<IIntegrationClient>.Create(
            new()
            {
                [nameof(IIntegrationClient.StartFlowAsync)] = _ =>
                    Task.FromResult(
                        Step("external_step", "auth") with
                        {
                            Url = "https://example.test/oauth",
                        }
                    ),
                [nameof(IIntegrationClient.AbortFlowAsync)] = _ =>
                {
                    aborts++;
                    return Task.CompletedTask;
                },
            }
        );

        var step = await FlowWalker.ForConfig(client, Output).FirstStepAsync("oauth", Ct);

        Assert.Equal("external_step", step.Type);
        Assert.Equal(1, aborts);
    }
}
