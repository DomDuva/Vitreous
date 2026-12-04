using Vitreous.Abstractions;
using Vitreous.Agents;

namespace Vitreous.AgentsTests.InvalidTools;

// Both are named "get_order": one by its type name, one explicitly.
[AgentTool]
internal sealed record GetOrder(string Number) : IQuery<string>;

[AgentTool("get_order")]
internal sealed record FindOrderQuery(string Number) : IQuery<string>;

// Dots are not allowed in tool names.
[AgentTool("orders.cancel")]
internal sealed record CancelOrderCommand(string Number) : ICommand;

[AgentTool]
internal sealed record OrderShipped(string Number) : INotification;

// Everything is internal (visible to Vitreous.AgentsTests only), so the source generator in
// Vitreous.AgentsTests, which registers the public [AgentTool] messages of referenced assemblies,
// leaves these out. Scanning the assembly by reflection still finds them.
internal sealed class GetOrderHandler : IQueryHandler<GetOrder, string>
{
    public ValueTask<Vitreous.Result<string>> Handle(GetOrder query, CancellationToken ct = default) => ValueTask.FromResult<Vitreous.Result<string>>(query.Number);
}

internal sealed class FindOrderHandler : IQueryHandler<FindOrderQuery, string>
{
    public ValueTask<Vitreous.Result<string>> Handle(FindOrderQuery query, CancellationToken ct = default) => ValueTask.FromResult<Vitreous.Result<string>>(query.Number);
}

internal sealed class CancelOrderHandler : ICommandHandler<CancelOrderCommand>
{
    public ValueTask<Vitreous.Result> Handle(CancelOrderCommand command, CancellationToken ct = default) => ValueTask.FromResult(Vitreous.Result.Success);
}
