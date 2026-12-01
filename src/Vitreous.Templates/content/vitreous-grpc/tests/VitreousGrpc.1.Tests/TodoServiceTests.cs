using Google.Rpc;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using VitreousGrpc._1.Protos;

namespace VitreousGrpc._1.Tests;

/// <summary>
/// Runs the whole app in memory: the gRPC service, the generated dispatcher, the pipeline
/// behaviors and the handlers, called through the generated client the way another app calls them.
/// </summary>
public sealed class TodoServiceTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly GrpcChannel _channel;
    private readonly TodoService.TodoServiceClient _client;

    public TodoServiceTests(WebApplicationFactory<Program> factory)
    {
        // The channel sends its HTTP/2 calls to the in-memory server: no port, no network.
        _channel = GrpcChannel.ForAddress(factory.Server.BaseAddress, new GrpcChannelOptions { HttpHandler = factory.Server.CreateHandler() });
        _client  = new TodoService.TodoServiceClient(_channel);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_created_todo_can_be_read()
    {
        var created = await _client.CreateTodoAsync(new CreateTodoRequest { Title = "Write the first feature" }, cancellationToken: Ct);

        var todo = await _client.GetTodoAsync(new GetTodoRequest { Id = created.Id }, cancellationToken: Ct);

        Assert.Equal("Write the first feature", todo.Title);
        Assert.False(todo.Done);
    }

    [Fact]
    public async Task The_todos_are_streamed_to_the_client()
    {
        await _client.CreateTodoAsync(new CreateTodoRequest { Title = "Stream me" }, cancellationToken: Ct);

        using var call = _client.ListTodos(new ListTodosRequest(), cancellationToken: Ct);
        var titles = new List<string>();
        await foreach (var todo in call.ResponseStream.ReadAllAsync(Ct))
            titles.Add(todo.Title);

        Assert.Contains("Stream me", titles);
    }

    [Fact]
    public async Task Completing_a_todo_marks_it_done()
    {
        var created = await _client.CreateTodoAsync(new CreateTodoRequest { Title = "Ship it" }, cancellationToken: Ct);

        await _client.CompleteTodoAsync(new CompleteTodoRequest { Id = created.Id }, cancellationToken: Ct);

        Assert.True((await _client.GetTodoAsync(new GetTodoRequest { Id = created.Id }, cancellationToken: Ct)).Done);
    }

    [Fact]
    public async Task An_unknown_todo_is_not_found()
    {
        var call = _client.GetTodoAsync(new GetTodoRequest { Id = Guid.NewGuid().ToString() }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(StatusCode.NotFound, error.StatusCode);
    }

    [Fact]
    public async Task A_malformed_id_is_an_invalid_argument_on_the_id_field()
    {
        var call = _client.GetTodoAsync(new GetTodoRequest { Id = "42" }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Contains(FieldViolations(error), v => v.Field == "Id");
    }
#if (UseValidation)

    [Fact]
    public async Task A_todo_without_a_title_is_an_invalid_argument_on_the_title_field()
    {
        var call = _client.CreateTodoAsync(new CreateTodoRequest { Title = "" }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Contains(FieldViolations(error), v => v.Field == "Title");
    }
#else

    [Fact]
    public async Task A_todo_without_a_title_is_an_invalid_argument()
    {
        var call = _client.CreateTodoAsync(new CreateTodoRequest { Title = "" }, cancellationToken: Ct);

        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        Assert.Equal("A todo needs a title.", error.Status.Detail);
    }
#endif

    // The failures per field, from the grpc-status-details-bin trailer (the gRPC rich error model).
    private static IEnumerable<BadRequest.Types.FieldViolation> FieldViolations(RpcException error) =>
        error.GetRpcStatus()?.GetDetail<BadRequest>()?.FieldViolations ?? [];

    public void Dispose() => _channel.Dispose();
}
