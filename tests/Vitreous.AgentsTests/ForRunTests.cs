using Microsoft.Agents.AI;

namespace Vitreous.AgentsTests;

public sealed class ForRunTests
{
    [Fact]
    public async Task ForRun_PassesTheRunIdAndItemsToEveryCall()
    {
        var sink = new RecordingAuditSink();
        using var provider = TestHost.Create(services: s => s.AddSingleton<IAgentToolAuditSink>(sink));
        var tools = provider.GetRequiredService<IVitreousAgentTools>()
            .ForRun("run-1", new Dictionary<object, object?> { ["agent"] = "ops" });

        var who = await tools.Single(t => t.Name == "who_am_i").Call(context: new Dictionary<object, object?> { [AgentToolCall.CallIdKey] = "call-1" });

        who.GetProperty("callId").GetString().Should().Be("call-1");
        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.RunId.Should().Be("run-1");
        entry.Items["agent"].Should().Be("ops");
    }

    [Fact]
    public void ForRun_KeepsApprovalAndTheToolBehindIt()
    {
        using var provider = TestHost.Create();
        var tools = provider.GetRequiredService<IVitreousAgentTools>();

        var scoped = tools.ForRun("run-1").ToDictionary(t => t.Name);

        scoped.Keys.Should().BeEquivalentTo(tools.Tools.Select(t => t.Name));
        scoped["delete_order"].Should().BeOfType<ApprovalRequiredAIFunction>();
        scoped["get_order"].Should().NotBeOfType<ApprovalRequiredAIFunction>();
        scoped["delete_order"].GetService<VitreousAgentTool>()!.Descriptor.Name.Should().Be("delete_order");
    }

    [Fact]
    public void ForRun_Filters()
    {
        using var provider = TestHost.Create();

        provider.GetRequiredService<IVitreousAgentTools>().ForRun("run-1", predicate: d => d.Tags.Contains("shipping"))
            .Select(t => t.Name).Should().Equal("ship_order");
    }

    [Fact]
    public async Task ForRun_CountsBudgetsPerRun()
    {
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });
        var tools = provider.GetRequiredService<IVitreousAgentTools>();
        AIFunction GetOrder(string run) => tools.ForRun(run).Single(t => t.Name == "get_order");

        await GetOrder("a").Call(new { orderNumber = "SO-1001" });
        var second = await GetOrder("a").Call(new { orderNumber = "SO-1001" });
        var otherRun = await GetOrder("b").Call(new { orderNumber = "SO-1001" });

        second.GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
        otherRun.GetProperty("number").GetString().Should().Be("SO-1001");
    }

    [Fact]
    public async Task ForRun_ToolsStillAskForApprovalInAgentFramework()
    {
        var sink = new RecordingAuditSink();
        using var provider = TestHost.Create(services: s => s.AddSingleton<IAgentToolAuditSink>(sink));
        var tools = provider.GetRequiredService<IVitreousAgentTools>();

        var model = new ScriptedChatClient(history =>
            history.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Any()
                ? ScriptedChatClient.Text("Deleted")
                : ScriptedChatClient.Call("delete-1", "delete_order", new { orderNumber = "SO-7" }));

        var agent = new HarnessAgent(
            model,
            new HarnessAgentOptions
            {
                ChatOptions                = new ChatOptions { Tools = [.. tools.ForRun("run-9")] },
                DisableFileMemory          = true,
                DisableWebSearch           = true,
                DisableTodoProvider        = true,
                DisableAgentModeProvider   = true,
                DisableAgentSkillsProvider = true,
                DisableOpenTelemetry       = true,
                DisableCompaction          = true,
            },
            loggerFactory: null,
            services: provider);
        var session = await agent.CreateSessionAsync();

        var first = await agent.RunAsync("Delete SO-7.", session);
        var request = first.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Should().ContainSingle().Subject;
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();

        await agent.RunAsync(new ChatMessage(ChatRole.User, [request.CreateResponse(true)]), session);

        provider.GetRequiredService<OrderStore>().Calls.Should().Equal("delete SO-7");
        sink.Entries.Should().ContainSingle().Which.RunId.Should().Be("run-9");
    }
}
