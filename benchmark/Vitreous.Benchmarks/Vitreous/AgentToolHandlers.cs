using Vitreous;
using Vitreous.Abstractions;
using Vitreous.Agents;

namespace Vitreous.Benchmarks.AgentToolHandlers;

public sealed record PriceDto(string Sku, decimal Price);

/// <summary>Gets the price of a product.</summary>
/// <param name="Sku">The product's stock keeping unit.</param>
[AgentTool]
public sealed record GetPriceQuery(string Sku) : IQuery<PriceDto>;

public sealed class GetPriceHandler : IQueryHandler<GetPriceQuery, PriceDto>
{
    public ValueTask<Result<PriceDto>> Handle(GetPriceQuery query, CancellationToken ct = default)
        => new(Result<PriceDto>.Ok(Prices.Lookup(query.Sku)));
}

/// <summary>The work both tools do, so the benchmark measures only the tool plumbing.</summary>
public static class Prices
{
    public static PriceDto Lookup(string sku) => new(sku, 9.99m);
}
