using Microsoft.Extensions.Logging;
using Vitreous.Caching;

namespace Vitreous.AgentsTests;

public sealed class AuditTests
{
    private static (ServiceProvider Provider, RecordingAuditSink Sink) Create(
        CapturingLoggerFactory? logs = null,
        Action<IServiceCollection>? services = null)
    {
        var sink = new RecordingAuditSink();
        var provider = TestHost.Create(logs: logs, services: s =>
        {
            s.AddSingleton<IAgentToolAuditSink>(sink);
            services?.Invoke(s);
        });
        return (provider, sink);
    }

    [Fact]
    public async Task Success_IsRecordedWithTheCallAndRunIds()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("get_order").Call(
            new { orderNumber = "SO-1001" },
            new Dictionary<object, object?> { [AgentToolCall.CallIdKey] = "call-1", [AgentToolCall.RunIdKey] = "run-1", ["agent"] = "ops" });

        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.Tool.Name.Should().Be("get_order");
        entry.Outcome.Should().Be(AgentToolOutcome.Succeeded);
        entry.ErrorCode.Should().BeNull();
        entry.CallId.Should().Be("call-1");
        entry.RunId.Should().Be("run-1");
        entry.Items["agent"].Should().Be("ops");
        entry.IsDryRun.Should().BeFalse();
        entry.IsCacheHit.Should().BeFalse();
        entry.Duration.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        entry.Arguments.GetRawText().Should().Be("""{"orderNumber":"SO-1001"}""");
    }

    [Fact]
    public async Task HandlerError_IsRecordedWithItsCode()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("get_order").Call(new { orderNumber = "SO-9" });

        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.Outcome.Should().Be(AgentToolOutcome.Failed);
        entry.ErrorCode.Should().Be("NOT_FOUND");
    }

    [Fact]
    public async Task InvalidArguments_AreRecordedAsSent()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("get_order").Call(new { orderNumber = 1001 });

        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.Outcome.Should().Be(AgentToolOutcome.InvalidArguments);
        entry.ErrorCode.Should().Be("VALIDATION");
        entry.Arguments.GetRawText().Should().Be("""{"orderNumber":1001}""");
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Exception_IsRecordedAsFaulted()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("explode").Call(new { secret = "hunter2" });

        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.Outcome.Should().Be(AgentToolOutcome.Faulted);
        entry.ErrorCode.Should().Be("INTERNAL");
    }

    [Fact]
    public async Task Cancellation_IsRecordedAndStillThrown()
    {
        var (provider, sink) = Create();
        using var _ = provider;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var call = async () => await provider.Tool("wait_forever").InvokeAsync(new AIFunctionArguments(), cts.Token);

        await call.Should().ThrowAsync<OperationCanceledException>();
        var entry = sink.Entries.Should().ContainSingle().Subject;
        entry.Outcome.Should().Be(AgentToolOutcome.Canceled);
        entry.ErrorCode.Should().BeNull();
    }

    [Fact]
    public async Task SensitiveValues_AreMaskedEverywhereInTheArguments()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("connect_database").Call(new
        {
            host = "db1",
            APIKEY = "key-123",
            credentials = new { user = "app", password = "pw-1" },
            replicas = new[] { new { user = "ro", password = "pw-2" } },
        });

        sink.Entries.Should().ContainSingle().Which.Arguments.GetRawText().Should().Be(
            """{"host":"db1","APIKEY":"***","credentials":{"user":"app","password":"***"},"replicas":[{"user":"ro","password":"***"}]}""");
    }

    [Fact]
    public async Task SensitivePropertyAttribute_IsMasked()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        await provider.Tool("explode").Call(new { secret = "hunter2" });

        sink.Entries.Should().ContainSingle().Which.Arguments.GetRawText().Should().Be("""{"secret":"***"}""");
    }

    [Fact]
    public async Task Sinks_AreResolvedFromTheCallScope()
    {
        var entries = new List<(AgentToolAuditEntry Entry, Guid ScopeId)>();
        using var provider = TestHost.Create(services: s => s.AddScoped<IAgentToolAuditSink>(sp =>
            new DelegateSink((entry, _) =>
            {
                lock (entries) entries.Add((entry, sp.GetRequiredService<ScopedMarker>().Id));
                return default;
            })));

        var output = await provider.Tool("who_am_i").Call();

        entries.Should().ContainSingle().Which.ScopeId.Should().Be(output.GetProperty("scopeId").GetGuid());
    }

    [Fact]
    public async Task FailingSink_IsLoggedAndDoesNotChangeTheOutput()
    {
        var logs = new CapturingLoggerFactory();
        var (provider, sink) = Create(logs, s => s.AddSingleton<IAgentToolAuditSink>(
            new DelegateSink((_, _) => throw new InvalidOperationException("audit db down"))));
        using var _ = provider;

        var output = await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" });

        output.GetProperty("number").GetString().Should().Be("SO-1001");
        sink.Entries.Should().ContainSingle();
        logs.Entries.Should().Contain(e => e.Level == LogLevel.Error && e.Exception!.Message == "audit db down");
    }

    [Fact]
    public async Task DefaultSink_LogsEveryCallWithoutTheArguments()
    {
        var logs = new CapturingLoggerFactory();
        using var provider = TestHost.Create(logs: logs);

        await provider.Tool("explode").Call(new { secret = "hunter2" }, new Dictionary<object, object?> { [AgentToolCall.RunIdKey] = "run-7" });

        var line = logs.Categorized.Should().ContainSingle(e => e.Category == "Vitreous.Agents.Audit").Subject;
        line.Level.Should().Be(LogLevel.Information);
        line.Message.Should().StartWith("Agent tool explode: Faulted in ").And.Contain("error INTERNAL").And.Contain("run run-7");
        logs.Entries.Should().NotContain(e => e.Message.Contains("hunter2"));
    }

    [Fact]
    public async Task CacheHit_IsRecorded()
    {
        var (provider, sink) = Create(services: s =>
        {
            s.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
            s.AddDistributedMemoryCache();
            s.AddVitreousCaching();
        });
        using var _ = provider;

        await provider.Tool("get_price").Call(new { sku = "SKU-1" });
        await provider.Tool("get_price").Call(new { sku = "SKU-1" });

        sink.Entries.Select(e => e.IsCacheHit).Should().Equal(false, true);
        provider.GetRequiredService<OrderStore>().Calls.Should().Equal("price SKU-1");
    }

    [Fact]
    public async Task CacheHitOfAQueryTheHandlerSends_IsNotACacheHitOfTheCall()
    {
        var (provider, sink) = Create(services: s =>
        {
            s.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
            s.AddDistributedMemoryCache();
            s.AddVitreousCaching();
        });
        using var _ = provider;

        await provider.Tool("get_price").Call(new { sku = "SKU-1" });
        var quote = await provider.Tool("get_quote").Call(new { sku = "SKU-1", quantity = 2 });

        quote.GetDecimal().Should().Be(19m);
        sink.Entries.Should().HaveCount(2);
        sink.Entries[1].Tool.Name.Should().Be("get_quote");
        sink.Entries[1].IsCacheHit.Should().BeFalse();
    }

    [Fact]
    public async Task PlainSend_IsNotAudited()
    {
        var (provider, sink) = Create();
        using var _ = provider;

        using (var scope = provider.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetOrderQuery("SO-1001"));

        sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public void MaskArguments_MasksSensitiveValuesForAnApprovalScreen()
    {
        using var provider = TestHost.Create();
        var tool = provider.Tool("connect_database").GetService<VitreousAgentTool>()!;

        var masked = tool.MaskArguments(new Dictionary<string, object?>
        {
            ["host"] = "db1",
            ["apiKey"] = "key-123",
            ["credentials"] = JsonSerializer.SerializeToElement(new { user = "app", password = "pw" }),
        });

        masked.GetRawText().Should().Be("""{"host":"db1","apiKey":"***","credentials":{"user":"app","password":"***"}}""");
    }

    private sealed class DelegateSink(Func<AgentToolAuditEntry, CancellationToken, ValueTask> write) : IAgentToolAuditSink
    {
        public ValueTask WriteAsync(AgentToolAuditEntry entry, CancellationToken cancellationToken) => write(entry, cancellationToken);
    }
}
