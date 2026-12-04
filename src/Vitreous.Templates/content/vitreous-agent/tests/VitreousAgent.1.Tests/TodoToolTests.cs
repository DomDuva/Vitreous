using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vitreous.Agents;
using VitreousAgent._1.Features.Todos;

namespace VitreousAgent._1.Tests;

/// <summary>Calls the tools the way an agent does, and checks the JSON the model reads.</summary>
public sealed class TodoToolTests : IDisposable
{
    private readonly IHost _host = Program.CreateBuilder().Build();

    private IVitreousAgentTools Tools => _host.Services.GetRequiredService<IVitreousAgentTools>();

    public void Dispose() => _host.Dispose();

    private async Task<JsonElement> Call(string tool, object arguments)
    {
        Assert.True(Tools.TryGetTool(tool, out var function));
        var args = JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());

        // Through the tool itself: the approval wrapper is for the agent loop, not for tests.
        return (JsonElement)(await function!.GetService<VitreousAgentTool>()!.InvokeAsync(new AIFunctionArguments(args), TestContext.Current.CancellationToken))!;
    }

    [Fact]
    public void Every_tool_has_a_description_and_the_right_risk()
    {
        Assert.All(Tools.Descriptors, tool => Assert.False(string.IsNullOrWhiteSpace(tool.Description), tool.Name));

        var risks = Tools.Descriptors.ToDictionary(d => d.Name, d => d.Risk);
        Assert.Equal(ToolRisk.Read, risks["list_todos"]);
        Assert.Equal(ToolRisk.Write, risks["add_todo"]);
        Assert.Equal(ToolRisk.Write, risks["complete_todo"]);
        Assert.Equal(ToolRisk.Destructive, risks["delete_todo"]);
    }

    [Fact]
    public async Task List_returns_the_open_todos()
    {
        var output = await Call("list_todos", new { });

        Assert.Equal(2, output.GetProperty("total").GetInt32());
        Assert.All(output.GetProperty("todos").EnumerateArray(), t => Assert.False(t.GetProperty("done").GetBoolean()));
    }

    [Fact]
    public async Task Add_without_a_title_is_a_validation_error_the_model_can_fix()
    {
        var output = await Call("add_todo", new { title = " " });

        Assert.Equal("VALIDATION", output.GetProperty("error").GetString());
        Assert.True(output.GetProperty("failures").TryGetProperty("title", out _));
    }

    [Fact]
    public async Task Completing_a_missing_todo_is_not_found()
    {
        var output = await Call("complete_todo", new { id = 99 });

        Assert.Equal("NOT_FOUND", output.GetProperty("error").GetString());
    }

    [Fact]
    public async Task The_delete_preview_deletes_nothing()
    {
        var preview = await Tools.PreviewAsync(new FunctionCallContent("call-1", "delete_todo",
            new Dictionary<string, object?> { ["id"] = 2 }), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Would delete \"Book the dentist\".", preview!.Value.GetString());
        Assert.NotNull(_host.Services.GetRequiredService<TodoStore>().Find(2));
    }
}
