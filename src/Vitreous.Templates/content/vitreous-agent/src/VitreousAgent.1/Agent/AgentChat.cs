using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Vitreous.Agents;

namespace VitreousAgent._1.Agent;

/// <summary>
/// A chat with the agent in the console. Tools that need approval stop the run: the chat shows what
/// the call would do and asks, then the run goes on with the answer.
/// </summary>
public sealed class AgentChat(IChatClient chatClient, IVitreousAgentTools tools, IServiceProvider services)
{
    public const string Instructions =
        "You help the user manage their to-do list. Use the tools to read and change it; never invent to-dos. " +
        "Look a to-do up with list_todos before you change it. When a tool returns an error, explain it briefly or fix your arguments and try again.";

    public async Task RunAsync(TextReader input, TextWriter output, CancellationToken cancellationToken)
    {
        // One run id per chat: budgets, the audit and traces group the tool calls by it.
        var runId = Guid.NewGuid().ToString("n");
        var runContext = new Dictionary<object, object?> { [AgentToolCall.RunIdKey] = runId };

        var agent = chatClient.AsAIAgent(
            instructions: Instructions,
            name: "todo-assistant",
            tools: [.. tools.ForRun(runId)],
            services: services);
        var session = await agent.CreateSessionAsync(cancellationToken);

        await output.WriteLineAsync("Ask about your to-dos. An empty line quits.");
        while (true)
        {
            await output.WriteAsync("> ");
            var line = await input.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line))
                return;

            var response = await agent.RunAsync(line, session, cancellationToken: cancellationToken);

            while (response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList() is { Count: > 0 } requests)
            {
                var answers = new List<AIContent>();
                foreach (var request in requests)
                    answers.Add(request.CreateResponse(await AskAsync(request, runContext, input, output, cancellationToken)));

                response = await agent.RunAsync(new ChatMessage(ChatRole.User, answers), session, cancellationToken: cancellationToken);
            }

            await output.WriteLineAsync(response.Text);
        }
    }

    private async Task<bool> AskAsync(
        ToolApprovalRequestContent request,
        Dictionary<object, object?> runContext,
        TextReader input,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        if (request.ToolCall is not FunctionCallContent call || !tools.TryGetTool(call.Name, out var function))
            return false;

        var tool = function.GetService<VitreousAgentTool>()!;
        await output.WriteLineAsync($"Approve {call.Name} ({tool.Descriptor.Risk.ToString().ToLowerInvariant()})?");
        await output.WriteLineAsync($"  arguments: {tool.MaskArguments(call.Arguments).GetRawText()}");

        // A tool marked SupportsDryRun can show what it would do before anyone approves it.
        if (await tools.PreviewAsync(call, runContext, cancellationToken) is { } preview)
            await output.WriteLineAsync($"  preview:   {(preview.ValueKind == System.Text.Json.JsonValueKind.String ? preview.GetString() : preview.GetRawText())}");

        await output.WriteAsync("  [y/N] ");
        var answer = await input.ReadLineAsync(cancellationToken);
        return answer?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
    }
}
