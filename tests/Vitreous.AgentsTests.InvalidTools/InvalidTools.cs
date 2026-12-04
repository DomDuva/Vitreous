using Vitreous.Abstractions;
using Vitreous.Agents;

namespace Vitreous.AgentsTests.InvalidTools;

// Both are named "get_order": one by its type name, one explicitly.
[AgentTool]
public sealed record GetOrder(string Number) : IQuery<string>;

[AgentTool("get_order")]
public sealed record FindOrderQuery(string Number) : IQuery<string>;

// Dots are not allowed in tool names.
[AgentTool("orders.cancel")]
public sealed record CancelOrderCommand(string Number) : ICommand;

[AgentTool]
public sealed record OrderShipped(string Number) : INotification;

// Handlers, so the generator in Vitreous.AgentsTests finds one for every message (VIT001).
public sealed class GetOrderHandler : IQueryHandler<GetOrder, string>
{
    public ValueTask<Vitreous.Result<string>> Handle(GetOrder query, CancellationToken ct = default) => ValueTask.FromResult<Vitreous.Result<string>>(query.Number);
}

public sealed class FindOrderHandler : IQueryHandler<FindOrderQuery, string>
{
    public ValueTask<Vitreous.Result<string>> Handle(FindOrderQuery query, CancellationToken ct = default) => ValueTask.FromResult<Vitreous.Result<string>>(query.Number);
}

public sealed class CancelOrderHandler : ICommandHandler<CancelOrderCommand>
{
    public ValueTask<Vitreous.Result> Handle(CancelOrderCommand command, CancellationToken ct = default) => ValueTask.FromResult(Vitreous.Result.Success);
}
