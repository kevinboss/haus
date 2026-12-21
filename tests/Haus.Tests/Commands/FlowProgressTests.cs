using System.Text.Json;
using Haus.Commands;
using Haus.HassClient;
using Haus.Output;
using Haus.Tests.Output;

namespace Haus.Tests.Commands;

[Collection(nameof(OutputHelperTests))]
public sealed class FlowProgressTests
{
    private const string DeviceLogin =
        """{"url":"https://github.com/login/device","code":"4C1E-A4CC"}""";

    private sealed record JsonOutput(bool Json = true, bool Porcelain = false) : IOutputSettings;

    private static readonly IOutputSettings Output = new JsonOutput();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OptionsFlowStep Step(string type, string? reason = null) =>
        new(
            FlowId: "f1",
            Handler: null,
            Type: type,
            StepId: "device",
            DataSchema: null,
            Errors: null,
            DescriptionPlaceholders: type == FlowProgress.ProgressType
                ? JsonSerializer.Deserialize<JsonElement>(DeviceLogin)
                : null,
            LastStep: null,
            Title: null,
            Data: null,
            Description: null,
            Reason: reason,
            ProgressAction: type == FlowProgress.ProgressType ? "wait_for_device" : null
        );

    private sealed class FakeFlow(params OptionsFlowStep[] reads)
    {
        private readonly Queue<OptionsFlowStep> _reads = new(reads);
        public int Reads { get; private set; }
        public int Aborts { get; private set; }

        public Task<OptionsFlowStep> ReadAsync(CancellationToken _)
        {
            Reads++;
            return Task.FromResult(_reads.Count > 1 ? _reads.Dequeue() : _reads.Peek());
        }

        public Task AbortAsync(CancellationToken _)
        {
            Aborts++;
            return Task.CompletedTask;
        }

        public Task<OptionsFlowStep> WaitAsync(
            OptionsFlowStep first,
            Func<TimeSpan, CancellationToken, Task>? delay = null
        ) =>
            FlowProgress.WaitAsync(
                Output,
                first,
                ReadAsync,
                AbortAsync,
                Ct,
                delay ?? ((_, _) => Task.CompletedTask)
            );
    }

    [Fact]
    public async Task A_step_that_is_not_progress_comes_back_unread()
    {
        var flow = new FakeFlow(Step("form"));
        var form = Step("form");

        Assert.Same(form, await flow.WaitAsync(form));
        Assert.Equal(0, flow.Reads);
    }

    [Fact]
    public async Task Progress_is_read_again_until_home_assistant_moves_on()
    {
        var flow = new FakeFlow(
            Step(FlowProgress.ProgressType),
            Step(FlowProgress.ProgressType),
            Step("abort", "reconfigure_successful")
        );

        var result = await flow.WaitAsync(Step(FlowProgress.ProgressType));

        Assert.Equal("reconfigure_successful", result.Reason);
        Assert.Equal(3, flow.Reads);
        Assert.Equal(0, flow.Aborts);
    }

    [Fact]
    public async Task Progress_that_outlasts_the_limit_aborts_the_flow()
    {
        var flow = new FakeFlow(Step(FlowProgress.ProgressType));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            flow.WaitAsync(Step(FlowProgress.ProgressType))
        );

        Assert.Equal(
            "Still waiting for wait_for_device after 15 minutes. Nothing was saved.",
            ex.Message
        );
        Assert.Equal((int)(FlowProgress.Limit / FlowProgress.Interval), flow.Reads);
        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public async Task A_cancelled_wait_aborts_the_flow()
    {
        var flow = new FakeFlow(Step(FlowProgress.ProgressType));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            flow.WaitAsync(Step(FlowProgress.ProgressType), (_, _) =>
                throw new OperationCanceledException()
            )
        );

        Assert.Equal(1, flow.Aborts);
    }

    [Fact]
    public void The_waiting_line_names_the_action_and_what_the_user_needs() =>
        Assert.Equal(
            "Waiting for wait_for_device: url https://github.com/login/device, code 4C1E-A4CC",
            FlowProgress.Waiting(Step(FlowProgress.ProgressType))
        );
}
