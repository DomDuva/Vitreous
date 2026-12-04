using Microsoft.Extensions.Logging;

namespace Vitreous.Agents.McpTests;

public sealed class McpToolTests
{
    [Fact]
    public async Task Tools_AreListedWithTheirSchemaAndRiskAnnotations()
    {
        await using var host = await McpHost.StartAsync(o => o.ApprovalMode = McpApprovalMode.TrustClient);

        var tools = (await host.Client.ListToolsAsync()).ToDictionary(t => t.Name);

        tools.Keys.Should().BeEquivalentTo(["get_stock", "restock", "purge_product"]);
        var stock = tools["get_stock"].ProtocolTool;
        stock.Description.Should().Be("Gets how many of a product are in stock.");
        stock.InputSchema.GetProperty("properties").GetProperty("sku").GetProperty("description").GetString()
            .Should().Be("The product's stock keeping unit.");
        stock.Annotations!.ReadOnlyHint.Should().BeTrue();
        stock.Annotations.DestructiveHint.Should().BeFalse();
        tools["restock"].ProtocolTool.Annotations!.ReadOnlyHint.Should().BeFalse();
        tools["restock"].ProtocolTool.Annotations!.DestructiveHint.Should().BeFalse();
        tools["purge_product"].ProtocolTool.Annotations!.DestructiveHint.Should().BeTrue();
    }

    [Fact]
    public async Task Call_ReturnsTheToolOutput()
    {
        await using var host = await McpHost.StartAsync();

        var (output, isError) = await host.CallAsync("get_stock", new { sku = "SKU-1" });

        output.GetInt32().Should().Be(12);
        isError.Should().BeFalse();
    }

    [Fact]
    public async Task HandlerError_IsAnErrorResult()
    {
        await using var host = await McpHost.StartAsync();

        var (output, isError) = await host.CallAsync("get_stock", new { sku = "SKU-9" });

        isError.Should().BeTrue();
        output.GetProperty("error").GetString().Should().Be("NOT_FOUND");
    }

    [Fact]
    public async Task Exclude_LeavesOutToolsThatNeedApproval()
    {
        await using var host = await McpHost.StartAsync(o => o.ApprovalMode = McpApprovalMode.Exclude);

        (await host.Client.ListToolsAsync()).Select(t => t.Name).Should().Equal("get_stock");
    }

    [Fact]
    public async Task Filter_ChoosesTheTools()
    {
        await using var host = await McpHost.StartAsync(o =>
        {
            o.ApprovalMode = McpApprovalMode.TrustClient;
            o.Filter = d => d.Risk != ToolRisk.Destructive;
        });

        (await host.Client.ListToolsAsync()).Select(t => t.Name).Should().BeEquivalentTo(["get_stock", "restock"]);
    }

    [Fact]
    public async Task Elicit_AsksWithMaskedArgumentsAndThePreview_ThenRuns()
    {
        await using var host = await McpHost.StartAsync(elicit: _ => McpHost.Answer(approve: true));

        var (output, isError) = await host.CallAsync("restock", new { sku = "SKU-1", quantity = 5, supplierPin = "4321" });

        isError.Should().BeFalse();
        output.GetString().Should().Be("Ordered 5 of SKU-1.");
        host.Warehouse.Calls.Should().Equal("restock SKU-1 5");

        var question = host.Elicitations.Should().ContainSingle().Subject;
        question.Message.Should().Contain("Approve restock (write)?")
            .And.Contain("\"supplierPin\":\"***\"")
            .And.Contain("Preview: Would order 5 of SKU-1.")
            .And.NotContain("4321");
    }

    [Theory]
    [InlineData(false, "accept")]
    [InlineData(true, "decline")]
    [InlineData(true, "cancel")]
    public async Task Elicit_NotApproved_DoesNotRun(bool approve, string action)
    {
        await using var host = await McpHost.StartAsync(elicit: _ => McpHost.Answer(approve, action));

        var (output, isError) = await host.CallAsync("purge_product", new { sku = "SKU-1" });

        isError.Should().BeTrue();
        output.GetProperty("error").GetString().Should().Be("APPROVAL_DENIED");
        host.Warehouse.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Elicit_WithAClientThatCannotElicit_RefusesTheCall()
    {
        await using var host = await McpHost.StartAsync();

        var (output, isError) = await host.CallAsync("purge_product", new { sku = "SKU-1" });

        isError.Should().BeTrue();
        output.GetProperty("error").GetString().Should().Be("APPROVAL_REQUIRED");
        host.Warehouse.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadTools_NeedNoApproval()
    {
        await using var host = await McpHost.StartAsync(elicit: _ => throw new InvalidOperationException("should not ask"));

        (await host.CallAsync("get_stock", new { sku = "SKU-1" })).IsError.Should().BeFalse();
        host.Elicitations.Should().BeEmpty();
    }

    [Fact]
    public async Task TrustClient_RunsWithoutAskingAndWarnsAboutDestructiveTools()
    {
        var logs = new CapturingLoggerFactory();
        await using var host = await McpHost.StartAsync(o => o.ApprovalMode = McpApprovalMode.TrustClient, logs: logs);

        await host.Client.ListToolsAsync();
        var (_, isError) = await host.CallAsync("purge_product", new { sku = "SKU-1" });

        isError.Should().BeFalse();
        host.Warehouse.Calls.Should().Equal("purge SKU-1");
        logs.Messages.Should().ContainSingle(m => m.Contains("TrustClient") && m.Contains("purge_product"));
    }

    [Fact]
    public async Task BadArguments_AreAnErrorTheModelCanFix()
    {
        await using var host = await McpHost.StartAsync();

        var (output, isError) = await host.CallAsync("get_stock", new { sku = 1 });

        isError.Should().BeTrue();
        output.GetProperty("error").GetString().Should().Be("VALIDATION");
    }
}

public sealed class McpRunIdTests
{
    [Fact]
    public async Task A_session_without_an_id_still_gets_one_run_id_for_budgets()
    {
        await using var host = await McpHost.StartAsync(configureTools: o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });

        var first = await host.CallAsync("get_stock", new { sku = "SKU-1" });
        var second = await host.CallAsync("get_stock", new { sku = "SKU-1" });

        first.IsError.Should().BeFalse();
        second.Output.GetProperty("error").GetString().Should().Be("BUDGET_EXCEEDED");
    }
}

internal sealed class CapturingLoggerFactory : ILoggerFactory
{
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages { get { lock (_messages) return _messages.ToArray(); } }

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }

    private sealed class Logger(CapturingLoggerFactory owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (owner._messages) owner._messages.Add(formatter(state, exception));
        }
    }
}
