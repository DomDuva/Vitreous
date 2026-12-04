using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Vitreous;
using Vitreous.Agents;
using Vitreous.Sample.Agents;

var services = new ServiceCollection();
services.AddSingleton<OrderBook>();
services.AddSingleton<IAgentToolAuditSink, ConsoleAuditSink>();
services.AddVitreousHandlers();     // generated: the handlers, and the [AgentTool] messages as tools
services.AddVitreousAgentTools(options =>
{
    options.JsonSerializerOptions = new JsonSerializerOptions
    {
        TypeInfoResolver            = JsonTypeInfoResolver.Combine(SampleJsonContext.Default, AIJsonUtilities.DefaultOptions.TypeInfoResolver),
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    // A model stuck in a loop gets a BUDGET_EXCEEDED error instead of calling the tool again.
    options.DefaultBudget = new AgentToolBudget { MaxCallsPerMinute = 30 };
});

await using var provider = services.BuildServiceProvider();
var tools = provider.GetRequiredService<IVitreousAgentTools>();

Console.WriteLine("Tools");
foreach (var tool in tools.Descriptors)
{
    Console.WriteLine($"  {tool.Name} ({tool.Risk.ToString().ToLowerInvariant()}{(tool.RequiresApproval ? ", needs approval" : "")}): {tool.Description}");
    foreach (var parameter in tool.JsonSchema.GetProperty("properties").EnumerateObject())
        Console.WriteLine($"    {parameter.Name}: {(parameter.Value.TryGetProperty("description", out var d) ? d.GetString() : "(no description)")}");
}

var agent = new HarnessAgent(
    new ScriptedModel(),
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

Console.WriteLine();
Console.WriteLine("> Cancel order SO-1001, the customer changed their mind.");
var response = await agent.RunAsync("Cancel order SO-1001, the customer changed their mind.", session);

// cancel_order is a Write tool, so it needs approval: the run stops and asks.
var approval = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Single();
var call = (FunctionCallContent)approval.ToolCall;
Console.WriteLine($"  approval needed: {call.Name}({string.Join(", ", call.Arguments!.Select(a => $"{a.Key}: {a.Value}"))})");

// cancel_order supports a dry run, so the approval screen can show what it would do.
var preview = await tools.PreviewAsync(call);
Console.WriteLine($"  preview: {preview?.GetString()}");
Console.WriteLine("  approved");

response = await agent.RunAsync(new ChatMessage(ChatRole.User, [approval.CreateResponse(true)]), session);
Console.WriteLine(response.Text);

var order = provider.GetRequiredService<OrderBook>().Find("SO-1001")!;
Console.WriteLine($"SO-1001 is {order.Status.ToString().ToLowerInvariant()}");
return order.Status == OrderStatus.Cancelled ? 0 : 1;
