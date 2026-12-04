using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Vitreous.AgentsTests;

public sealed class TelemetryTests : IDisposable
{
    private readonly ConcurrentBag<Activity> _activities = [];
    private readonly ActivityListener _listener;

    public TelemetryTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo  = source => source.Name == VitreousTelemetry.ActivitySourceName,
            Sample          = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose() => _listener.Dispose();

    // Tests run in parallel and every listener sees every span, so find ours by its call id.
    private Activity ToolSpan(string callId) =>
        _activities.Single(a => a.OperationName.StartsWith("vitreous agent_tool ") && (string?)a.GetTagItem("gen_ai.tool.call.id") == callId);

    private static Dictionary<object, object?> Context(string callId, string? runId = null)
    {
        var context = new Dictionary<object, object?> { [AgentToolCall.CallIdKey] = callId };
        if (runId is not null) context[AgentToolCall.RunIdKey] = runId;
        return context;
    }

    [Fact]
    public async Task ToolCall_HasASpanWithTheGenAiToolAttributes()
    {
        using var provider = TestHost.Create();
        var callId = Guid.NewGuid().ToString();

        await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" }, Context(callId, "run-1"));

        var span = ToolSpan(callId);
        span.DisplayName.Should().Be("vitreous agent_tool get_order");
        span.Kind.Should().Be(ActivityKind.Internal);
        span.GetTagItem("gen_ai.tool.name").Should().Be("get_order");
        span.GetTagItem("gen_ai.tool.type").Should().Be("function");
        span.GetTagItem("vitreous.agent.risk").Should().Be("read");
        span.GetTagItem("vitreous.agent.run_id").Should().Be("run-1");
        span.GetTagItem("vitreous.agent.outcome").Should().Be("succeeded");
        span.Status.Should().Be(ActivityStatusCode.Unset);
    }

    [Fact]
    public async Task DispatchSpan_NestsUnderTheToolSpan()
    {
        using var provider = TestHost.Create();
        var callId = Guid.NewGuid().ToString();

        await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" }, Context(callId));

        var tool = ToolSpan(callId);
        _activities.Should().Contain(a => a.ParentSpanId == tool.SpanId && a.OperationName == "vitreous query GetOrderQuery");
    }

    [Fact]
    public async Task ToolSpan_NestsUnderTheCallersSpan()
    {
        using var provider = TestHost.Create();
        using var source = new ActivitySource(VitreousTelemetry.ActivitySourceName);
        var callId = Guid.NewGuid().ToString();

        using (var parent = source.StartActivity("execute_tool get_order"))
        {
            await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" }, Context(callId));
            ToolSpan(callId).ParentSpanId.Should().Be(parent!.SpanId);
        }
    }

    [Theory]
    [InlineData("get_order", """{"orderNumber":"SO-9"}""", "failed", "NOT_FOUND")]
    [InlineData("get_order", """{"orderNumber":1}""", "invalid_arguments", "VALIDATION")]
    [InlineData("explode", """{"secret":"x"}""", "faulted", "INTERNAL")]
    public async Task FailedCall_IsAnErrorSpan(string tool, string arguments, string outcome, string errorType)
    {
        using var provider = TestHost.Create();
        var callId = Guid.NewGuid().ToString();

        await provider.Tool(tool).Call(JsonDocument.Parse(arguments).RootElement, Context(callId));

        var span = ToolSpan(callId);
        span.GetTagItem("vitreous.agent.outcome").Should().Be(outcome);
        span.GetTagItem("error.type").Should().Be(errorType);
        span.Status.Should().Be(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task Preview_IsMarkedAsADryRun()
    {
        using var provider = TestHost.Create();
        var callId = Guid.NewGuid().ToString();

        await provider.GetRequiredService<IVitreousAgentTools>().PreviewAsync(
            new FunctionCallContent(callId, "scale_deployment", new Dictionary<string, object?> { ["name"] = "web", ["replicas"] = 2 }));

        ToolSpan(callId).GetTagItem("vitreous.agent.dry_run").Should().Be(true);
    }

    [Fact]
    public async Task Counter_CountsCallsByToolAndOutcome()
    {
        var measurements = new ConcurrentBag<(long Value, Dictionary<string, object?> Tags)>();
        using var meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == VitreousTelemetry.MeterName && instrument.Name == "vitreous.agent_tool.calls")
                    listener.EnableMeasurementEvents(instrument);
            },
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            measurements.Add((value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value))));
        meters.Start();

        using var provider = TestHost.Create();
        await provider.Tool("who_am_i").Call();

        measurements.Should().Contain(m => m.Value == 1
            && (string?)m.Tags["gen_ai.tool.name"] == "who_am_i"
            && (string?)m.Tags["vitreous.agent.outcome"] == "succeeded");
    }
}
