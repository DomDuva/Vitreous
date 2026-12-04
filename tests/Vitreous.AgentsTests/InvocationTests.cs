using Microsoft.Extensions.Logging;

namespace Vitreous.AgentsTests;

public sealed class InvocationTests
{
    [Fact]
    public async Task Success_ReturnsTheValueAsJson()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" });

        output.GetRawText().Should().Be("""{"number":"SO-1001","status":"Open","total":42.5}""");
    }

    [Fact]
    public async Task CommandWithoutResult_ReturnsOk()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("delete_order").Call(new { orderNumber = "SO-7" });

        output.GetRawText().Should().Be("""{"ok":true}""");
        provider.GetRequiredService<OrderStore>().Calls.Should().Equal("delete SO-7");
    }

    [Fact]
    public async Task Failure_ReturnsTheErrorCodeAndMessage()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("get_order").Call(new { orderNumber = "SO-9" });

        output.GetRawText().Should().Be("""{"error":"NOT_FOUND","message":"Order SO-9 does not exist."}""");
    }

    [Fact]
    public async Task ValidationFailure_IncludesTheFieldFailures()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("ship_order").Call(new
        {
            orderNumber = "SO-1001",
            destination = new { street = "Main 1", country = "Netherlands" },
            note = (string?)null,
        });

        output.GetProperty("error").GetString().Should().Be("VALIDATION");
        output.GetProperty("failures").GetProperty("destination.country")[0].GetString()
            .Should().Be("Use a two-letter ISO country code.");
    }

    [Fact]
    public async Task MissingArgument_IsAValidationErrorAndTheHandlerDoesNotRun()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("get_order").Call(new { includeLines = true });

        output.GetProperty("error").GetString().Should().Be("VALIDATION");
        output.GetProperty("message").GetString().Should().Contain("orderNumber");
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task WrongArgumentType_IsAValidationError()
    {
        using var provider = TestHost.Create();

        var output = await provider.Tool("get_order").Call(new { orderNumber = 1001 });

        output.GetProperty("error").GetString().Should().Be("VALIDATION");
        provider.GetRequiredService<OrderStore>().Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Arguments_CanBePlainValuesAndAnyCase()
    {
        using var provider = TestHost.Create();
        var arguments = new AIFunctionArguments(new Dictionary<string, object?>
        {
            ["OrderNumber"] = "SO-1001",
            ["includeLines"] = true,
        });

        var output = await provider.Tool("get_order").InvokeAsync(arguments);

        output.Should().BeOfType<JsonElement>().Which.GetProperty("number").GetString().Should().Be("SO-1001");
    }

    [Fact]
    public async Task Exception_ReturnsAGenericInternalErrorAndLogsTheException()
    {
        var logs = new CapturingLoggerFactory();
        using var provider = TestHost.Create(logs: logs);

        var output = await provider.Tool("explode").Call(new { secret = "hunter2" });

        output.GetProperty("error").GetString().Should().Be("INTERNAL");
        output.GetRawText().Should().NotContain("internal-db-pw").And.NotContain("InvalidOperationException");

        var error = logs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error).Subject;
        error.Exception.Should().BeOfType<InvalidOperationException>();
        error.Message.Should().Contain("explode");
    }

    [Fact]
    public async Task SensitiveArguments_NeverReachTheOutputOrTheLogs()
    {
        var logs = new CapturingLoggerFactory();
        using var provider = TestHost.Create(logs: logs);

        var output = await provider.Tool("explode").Call(new { secret = "hunter2" });

        output.GetRawText().Should().NotContain("hunter2");
        logs.Entries.Should().NotBeEmpty();
        logs.Entries.Should().AllSatisfy(e => e.Message.Should().NotContain("hunter2"));
    }

    [Fact]
    public async Task EachCall_RunsInANewScope()
    {
        using var provider = TestHost.Create();
        var tool = provider.Tool("who_am_i");

        var first  = await tool.Call();
        var second = await tool.Call();

        first.GetProperty("scopeId").GetGuid().Should().NotBe(second.GetProperty("scopeId").GetGuid());
    }

    [Fact]
    public async Task AgentToolCall_IsSetDuringTheCallOnly()
    {
        using var provider = TestHost.Create();
        var context = new Dictionary<object, object?> { [AgentToolCall.CallIdKey] = "call-7", ["runId"] = "run-1" };

        var output = await provider.Tool("who_am_i").Call(context: context);

        output.GetProperty("tool").GetString().Should().Be("who_am_i");
        output.GetProperty("callId").GetString().Should().Be("call-7");
        output.GetProperty("runId").GetString().Should().Be("run-1");
        AgentToolCall.Current.Should().BeNull();
    }

    [Fact]
    public async Task AgentToolCall_IsNullForAPlainSend()
    {
        using var provider = TestHost.Create();
        using var scope = provider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new WhoAmICommand());

        result.Value.Tool.Should().BeNull();
    }

    [Fact]
    public async Task Cancellation_IsNotTurnedIntoToolOutput()
    {
        using var provider = TestHost.Create();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var call = async () => await provider.Tool("wait_forever").InvokeAsync(new AIFunctionArguments(), cancellation.Token);

        await call.Should().ThrowAsync<OperationCanceledException>();
    }
}
