using Microsoft.Agents.AI;

namespace Vitreous.AgentsTests;

/// <summary>
/// Runs the tools inside real agent loops with a scripted model: Microsoft.Extensions.AI's
/// FunctionInvokingChatClient, and an Agent Framework HarnessAgent for the approval round trip.
/// </summary>
public sealed class EndToEndTests
{
    private static readonly object _validShipment = new
    {
        orderNumber = "SO-1001",
        destination = new { street = "Main 1", country = "NL" },
        note = (string?)null,
        speed = "Express",
    };

    [Fact]
    public async Task FunctionInvokingChatClient_CallsTwoToolsAndTheModelFixesAValidationError()
    {
        using var provider = TestHost.Create(o => o.RequireApprovalFor.Remove(ToolRisk.Write));
        var tools = provider.GetRequiredService<IVitreousAgentTools>();
        var store = provider.GetRequiredService<OrderStore>();

        var model = new ScriptedChatClient(history =>
        {
            if (ScriptedChatClient.Result(history, "ship-2") is { } shipped)
                return ScriptedChatClient.Text("Shipped with " + shipped.GetProperty("trackingCode").GetString());

            if (ScriptedChatClient.Result(history, "ship-1") is { } failed)
            {
                // The model reads the validation failure and fixes the country.
                failed.GetProperty("failures").GetProperty("destination.country").GetArrayLength().Should().Be(1);
                return ScriptedChatClient.Call("ship-2", "ship_order", _validShipment);
            }

            if (ScriptedChatClient.Result(history, "get-1") is { } order)
            {
                order.GetProperty("status").GetString().Should().Be("Open");
                return ScriptedChatClient.Call("ship-1", "ship_order", new
                {
                    orderNumber = "SO-1001",
                    destination = new { street = "Main 1", country = "Netherlands" },
                    note = (string?)null,
                    speed = "Express",
                });
            }

            return ScriptedChatClient.Call("get-1", "get_order", new { orderNumber = "SO-1001" });
        });

        using var client = new FunctionInvokingChatClient(model);
        var response = await client.GetResponseAsync(
            "Ship order SO-1001 to the Netherlands, express.",
            new ChatOptions { Tools = [.. tools.Tools] });

        response.Text.Should().Be("Shipped with TRK-1");
        store.Calls.Should().Equal("get SO-1001", "ship SO-1001 to NL (Express)");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HarnessAgent_AsksForApprovalAndRunsTheHandlerOnlyWhenApproved(bool approve)
    {
        using var provider = TestHost.Create();
        var tools = provider.GetRequiredService<IVitreousAgentTools>();
        var store = provider.GetRequiredService<OrderStore>();

        var model = new ScriptedChatClient(history =>
            history.SelectMany(m => m.Contents).OfType<FunctionResultContent>().LastOrDefault() is { } result
                ? ScriptedChatClient.Text(result.Result is JsonElement { ValueKind: JsonValueKind.Object } output
                    && output.TryGetProperty("trackingCode", out var code)
                        ? "Shipped with " + code.GetString()
                        : "Not shipped")
                : ScriptedChatClient.Call("ship-1", "ship_order", _validShipment));

        var agent = new HarnessAgent(
            model,
            new HarnessAgentOptions
            {
                ChatOptions                = new ChatOptions { Tools = [.. tools.Tools] },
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

        var first = await agent.RunAsync("Ship SO-1001 to NL.", session);

        var request = first.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Should().ContainSingle().Subject;
        request.ToolCall.Should().BeOfType<FunctionCallContent>().Which.Name.Should().Be("ship_order");
        store.Calls.Should().BeEmpty("nothing runs before the approval");

        var second = await agent.RunAsync(new ChatMessage(ChatRole.User, [request.CreateResponse(approve)]), session);

        if (approve)
        {
            store.Calls.Should().Equal("ship SO-1001 to NL (Express)");
            second.Text.Should().Be("Shipped with TRK-1");
        }
        else
        {
            store.Calls.Should().BeEmpty();
            second.Text.Should().Be("Not shipped");
        }
    }
}
