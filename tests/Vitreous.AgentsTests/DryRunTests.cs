namespace Vitreous.AgentsTests;

public sealed class DryRunTests
{
    private static FunctionCallContent Call(string name, object arguments, string callId = "call-1") =>
        new(callId, name, JsonSerializer.SerializeToElement(arguments).Deserialize<Dictionary<string, object?>>()!);

    [Fact]
    public async Task Preview_RunsTheHandlerAsADryRun()
    {
        var sink = new RecordingAuditSink();
        using var provider = TestHost.Create(services: s => s.AddSingleton<IAgentToolAuditSink>(sink));
        var tools = provider.GetRequiredService<IVitreousAgentTools>();

        var preview = await tools.PreviewAsync(
            Call("scale_deployment", new { name = "web", replicas = 3 }),
            new Dictionary<object, object?> { [AgentToolCall.RunIdKey] = "run-1" });

        preview!.Value.GetString().Should().Be("Would scale web to 3 replicas.");
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();

        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.IsDryRun.Should().BeTrue();
        entry.CallId.Should().Be("call-1");
        entry.RunId.Should().Be("run-1");
    }

    [Fact]
    public async Task RealCall_IsNotADryRun()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("scale_deployment").GetService<VitreousAgentTool>()!
            .InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { ["name"] = "web", ["replicas"] = 3 }));

        output.Should().BeOfType<JsonElement>().Which.GetString().Should().Be("Scaled web to 3 replicas.");
        provider.GetRequiredService<OrderStore>().Calls.Should().Equal("scale web to 3");
    }

    [Fact]
    public async Task Preview_OfAToolWithoutDryRun_ReturnsNullAndRunsNothing()
    {
        using var provider = TestHost.Create();

        var preview = await provider.GetRequiredService<IVitreousAgentTools>()
            .PreviewAsync(Call("delete_order", new { orderNumber = "SO-7" }));

        preview.Should().BeNull();
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Preview_OfAnUnknownTool_Throws()
    {
        using var provider = TestHost.Create();

        var preview = async () => await provider.GetRequiredService<IVitreousAgentTools>().PreviewAsync(Call("nope", new { }));

        await preview.Should().ThrowAsync<ArgumentException>().WithMessage("*'nope'*");
    }

    [Fact]
    public async Task Preview_HasTheSameOutputShapeAsACall()
    {
        using var provider = TestHost.Create();

        var preview = await provider.GetRequiredService<IVitreousAgentTools>()
            .PreviewAsync(Call("scale_deployment", new { name = "web" }));

        preview!.Value.GetProperty("error").GetString().Should().Be("VALIDATION");
    }

    [Fact]
    public async Task Preview_IsNotCountedAgainstABudget()
    {
        using var provider = TestHost.Create(o => o.DefaultBudget = new AgentToolBudget { MaxCallsPerRun = 1 });
        var tools = provider.GetRequiredService<IVitreousAgentTools>();
        var run = new Dictionary<object, object?> { [AgentToolCall.RunIdKey] = "run-1" };

        await tools.PreviewAsync(Call("scale_deployment", new { name = "web", replicas = 3 }), run);
        await tools.PreviewAsync(Call("scale_deployment", new { name = "web", replicas = 3 }), run);
        var real = await provider.Tool("scale_deployment").GetService<VitreousAgentTool>()!
            .InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { ["name"] = "web", ["replicas"] = 3 }) { Context = run });

        real.Should().BeOfType<JsonElement>().Which.GetString().Should().Be("Scaled web to 3 replicas.");
    }
}
