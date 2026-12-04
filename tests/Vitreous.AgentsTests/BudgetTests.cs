using Microsoft.Extensions.Logging;

namespace Vitreous.AgentsTests;

public sealed class BudgetTests
{
    private static Dictionary<object, object?> Run(string id) => new() { [AgentToolCall.RunIdKey] = id };

    [Fact]
    public async Task PerRun_RefusesCallsOverTheLimitAsToolOutput()
    {
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 2 });
        var tool = provider.Tool("get_order");

        await tool.Call(new { orderNumber = "SO-1001" }, Run("a"));
        await tool.Call(new { orderNumber = "SO-1001" }, Run("a"));
        var third = await tool.Call(new { orderNumber = "SO-1001" }, Run("a"));
        var otherRun = await tool.Call(new { orderNumber = "SO-1001" }, Run("b"));

        third.GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
        third.GetProperty("message").GetString().Should()
            .Be("get_order may be called at most 2 times per run, and this run has used them all. Do not call it again; finish with what you have.");
        otherRun.GetProperty("number").GetString().Should().Be("SO-1001");
        provider.GetRequiredService<OrderStore>().Calls.Should().HaveCount(3);
    }

    [Fact]
    public async Task PerRun_CountsEachToolSeparately()
    {
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });

        await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" }, Run("a"));
        var other = await provider.Tool("get_quote").Call(new { sku = "SKU-1", quantity = 1 }, Run("a"));

        other.GetDecimal().Should().Be(9.5m);
    }

    [Fact]
    public async Task PerRun_WithoutARunId_DoesNotCountAndWarnsOnce()
    {
        var logs = new CapturingLoggerFactory();
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 }, logs);
        var tool = provider.Tool("get_order");

        await tool.Call(new { orderNumber = "SO-1001" });
        var second = await tool.Call(new { orderNumber = "SO-1001" });
        await tool.Call(new { orderNumber = "SO-1001" });

        second.GetProperty("number").GetString().Should().Be("SO-1001");
        logs.Entries.Where(e => e.Level == LogLevel.Warning && e.Message.Contains("without a run id"))
            .Should().ContainSingle().Which.Message.Should().Contain("vitreous.runId");
    }

    [Fact]
    public async Task PerMinute_IsASlidingWindowOverAllRuns()
    {
        var clock = new ManualTimeProvider();
        using var provider = TestHost.Create(
            o => o.Budgets["get_order"] = new AgentToolBudget { MaxCallsPerMinute = 2 },
            services: s => s.AddSingleton<TimeProvider>(clock));
        var tool = provider.Tool("get_order");

        await tool.Call(new { orderNumber = "SO-1001" }, Run("a"));
        clock.Advance(TimeSpan.FromSeconds(20));
        await tool.Call(new { orderNumber = "SO-1001" }, Run("b"));
        clock.Advance(TimeSpan.FromSeconds(10));
        var refused = await tool.Call(new { orderNumber = "SO-1001" }, Run("c"));
        clock.Advance(TimeSpan.FromSeconds(30));   // the first call is a minute old now
        var allowed = await tool.Call(new { orderNumber = "SO-1001" }, Run("c"));

        refused.GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
        refused.GetProperty("message").GetString().Should()
            .Be("get_order may be called at most 2 times per minute. Wait 30 seconds before calling it again, or finish with what you have.");
        allowed.GetProperty("number").GetString().Should().Be("SO-1001");
    }

    [Fact]
    public async Task ToolBudget_ReplacesTheDefault()
    {
        using var provider = TestHost.Create(o =>
        {
            o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 };
            o.Budgets["get_order"] = new AgentToolBudget { MaxCallsPerRun = 3 };
        });
        var tool = provider.Tool("get_order");

        for (var i = 0; i < 3; i++)
            (await tool.Call(new { orderNumber = "SO-1001" }, Run("a"))).TryGetProperty("error", out _).Should().BeFalse();

        (await tool.Call(new { orderNumber = "SO-1001" }, Run("a"))).GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
    }

    [Fact]
    public async Task CallsWithBadArguments_Count()
    {
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });
        var tool = provider.Tool("get_order");

        (await tool.Call(new { orderNumber = 1 }, Run("a"))).GetProperty("error").GetString().Should().Be("VALIDATION");
        (await tool.Call(new { orderNumber = "SO-1001" }, Run("a"))).GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
    }

    [Fact]
    public async Task RefusedCall_IsAudited()
    {
        var sink = new RecordingAuditSink();
        using var provider = TestHost.Create(
            o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 },
            services: s => s.AddSingleton<IAgentToolAuditSink>(sink));

        await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" }, Run("a"));
        await provider.Tool("get_order").Call(new { orderNumber = "SO-2" }, Run("a"));

        var refused = sink.Entries[1];
        refused.Outcome.Should().Be(AgentToolOutcome.BudgetExceeded);
        refused.ErrorCode.Should().Be("BUDGET_EXCEEDED");
        refused.Arguments.GetRawText().Should().Be("""{"orderNumber":"SO-2"}""");
    }

    [Fact]
    public void BudgetForAnUnknownTool_FailsAtStartup()
    {
        using var provider = TestHost.Create(o => o.Budgets["get_ordr"] = new AgentToolBudget { MaxCallsPerRun = 1 });

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>().WithMessage("*get_ordr*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void LimitBelowOne_Throws(int limit)
    {
        var perRun = () => new AgentToolBudget { MaxCallsPerRun = limit };
        var perMinute = () => new AgentToolBudget { MaxCallsPerMinute = limit };

        perRun.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("MaxCallsPerRun");
        perMinute.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("MaxCallsPerMinute");
    }
}
