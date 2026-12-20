using System.Text.Json;
using Haus.Commands.Integration;
using Haus.HassClient;
using Haus.Tests.HassClient;

namespace Haus.Tests.Commands;

public sealed class OptionsFlowWalkerTests
{
    private const string InitFields = """
        [{"type":"select","name":"printer_mode","required":true,"default":"lan"}]
        """;
    private const string LanFields = """
        [{"type":"string","name":"host","required":true,"default":"192.168.1.40"},
         {"type":"integer","name":"cache_size","required":false,"default":100}]
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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

        var walk = await new OptionsFlowWalker(flow.Client()).SubmitAsync(
            "e1",
            Inputs(null, """Lan={"cache_size":5}"""),
            Ct
        );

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

        var walk = await new OptionsFlowWalker(flow.Client()).SubmitAsync("e1", Inputs(), Ct);

        Assert.Equal("init", walk.Step.StepId);
        Assert.NotNull(walk.Step.Errors);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task Walk_to_stops_at_the_step_without_submitting_it()
    {
        var flow = new FakeFlow(
            Step("form", "init", InitFields, lastStep: false),
            Step("form", "Lan", LanFields, lastStep: true)
        );

        var walk = await new OptionsFlowWalker(flow.Client()).WalkToAsync(
            "e1",
            Inputs(),
            "Lan",
            Ct
        );

        Assert.Equal("Lan", walk.Step.StepId);
        Assert.Single(flow.Submitted);
        Assert.Equal(1, flow.Aborts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public async Task Walk_to_never_submits_a_step_that_may_save(bool? lastStep)
    {
        var flow = new FakeFlow(Step("form", "init", InitFields, lastStep: lastStep));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OptionsFlowWalker(flow.Client()).WalkToAsync("e1", Inputs(), "Lan", Ct)
        );

        Assert.Contains("would save the options", ex.Message);
        Assert.Empty(flow.Submitted);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task A_menu_needs_a_choice_and_the_error_lists_the_options()
    {
        var flow = new FakeFlow(Step("menu", "pick_firmware", menu: """["zigbee","thread"]"""));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OptionsFlowWalker(flow.Client()).SubmitAsync("e1", Inputs(), Ct)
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

        await new OptionsFlowWalker(flow.Client()).SubmitAsync(
            "e1",
            Inputs(null, """pick_firmware={"next_step_id":"thread"}"""),
            Ct
        );

        Assert.Equal(["""{"next_step_id":"thread"}"""], flow.Submitted);
    }

    [Fact]
    public async Task An_unknown_field_is_an_error_that_lists_the_step_fields()
    {
        var flow = new FakeFlow(Step("form", "init", InitFields));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OptionsFlowWalker(flow.Client()).SubmitAsync("e1", Inputs("""{"mode":"lan"}"""), Ct)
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
            new OptionsFlowWalker(flow.Client()).SubmitAsync(
                "e1",
                Inputs("""{"printer_mode":"lan"}""", """init={"printer_mode":"cloud"}"""),
                Ct
            )
        );
    }

    [Fact]
    public async Task Input_for_a_step_the_flow_never_reached_is_reported()
    {
        var flow = new FakeFlow(Step("form", "init", InitFields), Step("create_entry"));

        var walk = await new OptionsFlowWalker(flow.Client()).SubmitAsync(
            "e1",
            Inputs(null, """Lan={"cache_size":5}"""),
            Ct
        );

        Assert.Equal(["Lan"], walk.UnusedSteps);
    }

    [Theory]
    [InlineData("""Lan={"cache_size":5}""", null)]
    [InlineData("""={"a":1}""", "must look like")]
    [InlineData("Lan=[1,2]", "must be a JSON object")]
    [InlineData("Lan={oops", "not valid JSON")]
    public void Step_data_must_be_a_step_id_and_a_json_object(string item, string? error)
    {
        var message = StepInputs.Validate([item]);

        if (error is null)
            Assert.Null(message);
        else
            Assert.Contains(error, message);
    }
}
