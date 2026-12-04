using Vitreous.DevUI;
using Vitreous.DevUI.Extensions;
using Vitreous.DevUI.Tracing;

namespace Vitreous.AgentsTests;

public sealed class DevUITests
{
    private static ServiceProvider Create(Action<VitreousAgentToolOptions>? configure = null) =>
        TestHost.Create(configure, services: s => s.AddVitreousDevUI());

    private static TraceStore Activate(ServiceProvider provider)
    {
        provider.GetRequiredService<DevUIState>().IsActive = true;
        return provider.GetRequiredService<TraceStore>();
    }

    [Fact]
    public async Task Trace_RecordsTheToolCall_AlsoForSendsFromTheHandler()
    {
        using var provider = Create();
        var store = Activate(provider);

        await provider.Tool("get_quote").Call(
            new { sku = "SKU-1", quantity = 2 },
            new Dictionary<object, object?> { [AgentToolCall.CallIdKey] = "call-1", [AgentToolCall.RunIdKey] = "run-1" });

        var traces = store.GetAll();
        traces.Select(t => t.MessageType).Should().BeEquivalentTo(["GetPriceQuery", "GetQuoteQuery"]);
        traces.Should().OnlyContain(t => t.AgentTool == new AgentToolTrace("get_quote", "call-1", "run-1", "read", false));
    }

    [Fact]
    public async Task PlainSend_HasNoToolCall()
    {
        using var provider = Create();
        var store = Activate(provider);

        using (var scope = provider.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetOrderQuery("SO-1001"));

        store.GetAll().Should().ContainSingle().Which.AgentTool.Should().BeNull();
    }

    [Fact]
    public async Task CallsWhoseHandlerNeverRan_AreTracedWithMaskedArguments()
    {
        using var provider = Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });
        var store = Activate(provider);
        var run = new Dictionary<object, object?> { [AgentToolCall.RunIdKey] = "run-1" };

        await provider.Tool("connect_database").Call(new { host = 1 }, run);
        await provider.Tool("connect_database").Call(new { host = "db", apiKey = "secret-key", credentials = new { user = "u", password = "p" } }, run);

        var traces = store.GetAll();
        traces.Should().HaveCount(2).And.OnlyContain(t => !t.IsSuccess && t.HandlerType == "(not run)");
        traces[0].Error!.Code.Should().Be("VALIDATION");
        traces[1].Error!.Code.Should().Be("BUDGET_EXCEEDED");
        traces[1].SerializedInput.Should().Contain("\"apiKey\":\"***\"").And.NotContain("secret-key");
        traces[1].AgentTool!.RunId.Should().Be("run-1");
    }

    [Fact]
    public async Task Inactive_TracesNothing()
    {
        using var provider = Create();

        await provider.Tool("get_order").Call(new { orderNumber = 1 });

        provider.GetRequiredService<TraceStore>().GetAll().Should().BeEmpty();
    }
}
