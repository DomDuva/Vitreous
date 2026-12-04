using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VitreousAgent._1.Agent;
using VitreousAgent._1.Features.Todos;

namespace VitreousAgent._1.Tests;

/// <summary>A whole chat with a scripted model: the user asks, the model calls a tool, the user approves or not.</summary>
public sealed class AgentChatTests
{
    private static IHost Host(IChatClient model)
    {
        var builder = Program.CreateBuilder();
        builder.Services.AddSingleton(model);   // replaces the configured model
        return builder.Build();
    }

    // Asks to add a to-do, then tells the user what the tool returned.
    private static ScriptedModel AddsATodo() => new(history =>
        ScriptedModel.Result(history, "add-1") is { } result
            ? ScriptedModel.Text(result.TryGetProperty("error", out var error) ? "Could not add it: " + error.GetString() : "Added it.")
            : history.Any(m => m.Contents.OfType<FunctionResultContent>().Any())
                ? ScriptedModel.Text("I did not add it.")
                : ScriptedModel.Call("add-1", "add_todo", """{"title":"Buy milk"}"""));

    [Fact]
    public async Task An_approved_call_runs()
    {
        using var host = Host(AddsATodo());
        var output = new StringWriter();

        await host.Services.GetRequiredService<AgentChat>()
            .RunAsync(new StringReader("Remind me to buy milk\ny\n\n"), output, TestContext.Current.CancellationToken);

        Assert.Contains("Approve add_todo (write)?", output.ToString());
        Assert.Contains("Added it.", output.ToString());
        Assert.Contains(host.Services.GetRequiredService<TodoStore>().All(), t => t.Title == "Buy milk");
    }

    [Fact]
    public async Task A_denied_call_never_runs()
    {
        using var host = Host(AddsATodo());
        var output = new StringWriter();

        await host.Services.GetRequiredService<AgentChat>()
            .RunAsync(new StringReader("Remind me to buy milk\nn\n\n"), output, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(host.Services.GetRequiredService<TodoStore>().All(), t => t.Title == "Buy milk");
    }
}
