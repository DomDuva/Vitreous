using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Vitreous.Abstractions;
using VitreousGrpc._1.Common;
using VitreousGrpc._1.Protos;

namespace VitreousGrpc._1.Features.Todos;

/// <summary>
/// Implements the TodoService of <c>Protos/todos.proto</c>. Each call turns a request into a
/// message, and its Result into a reply or an RpcException. The handlers are the same as in an
/// API: only this mapping is gRPC. A call has a DI scope of its own, like an HTTP request.
/// </summary>
public sealed class TodoGrpcService(ISender sender) : TodoService.TodoServiceBase
{
    public override async Task<Todo> CreateTodo(CreateTodoRequest request, ServerCallContext context)
    {
        var created = await sender.Send(new CreateTodoCommand(request.Title), context.CancellationToken);
        return created.IsSuccess ? ToMessage(created.Value) : throw created.Error.ToRpcException();
    }

    public override async Task<Todo> GetTodo(GetTodoRequest request, ServerCallContext context)
    {
        var todo = await sender.Send(new GetTodoQuery(RpcInput.ParseId(request.Id)), context.CancellationToken);
        return todo.IsSuccess ? ToMessage(todo.Value) : throw todo.Error.ToRpcException();
    }

    public override async Task<Empty> CompleteTodo(CompleteTodoRequest request, ServerCallContext context)
    {
        var completed = await sender.Send(new CompleteTodoCommand(RpcInput.ParseId(request.Id)), context.CancellationToken);
        return completed.IsSuccess ? new Empty() : throw completed.Error.ToRpcException();
    }

    // A stream query maps to a server-streaming call: each item is written as soon as it is read.
    public override async Task ListTodos(ListTodosRequest request, IServerStreamWriter<Todo> responseStream, ServerCallContext context)
    {
        var stream = await sender.CreateStream(new ListTodosQuery(), context.CancellationToken);
        if (stream.IsFailure)
            throw stream.Error.ToRpcException();

        await foreach (var todo in stream.Value.WithCancellation(context.CancellationToken))
            await responseStream.WriteAsync(ToMessage(todo), context.CancellationToken);
    }

    private static Todo ToMessage(TodoDto todo) => new() { Id = todo.Id.ToString(), Title = todo.Title, Done = todo.Done };
}
