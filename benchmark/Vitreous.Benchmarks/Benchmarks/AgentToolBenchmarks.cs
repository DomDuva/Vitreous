using System.ComponentModel;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Vitreous.Agents;
using Vitreous.Benchmarks.AgentToolHandlers;

namespace Vitreous.Benchmarks.Benchmarks;

/// <summary>
/// One tool call as an agent loop makes it: JSON arguments in, JSON result out.
///
///   • AIFunctionFactory: a hand-written function over the same lookup, bound by reflection
///     (<see cref="AIFunctionFactory.Create(Delegate, AIFunctionFactoryOptions?)"/>).
///   • Vitreous: the generated <see cref="VitreousAgentTool"/>, which binds the arguments to the
///     query, opens a DI scope, sends it through the mediator and maps the <c>Result</c>.
///
/// The difference is what Vitreous adds per call (scope, dispatch, typed errors) next to a model
/// round trip that takes hundreds of milliseconds.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
public class AgentToolBenchmarks
{
    private ServiceProvider _provider = null!;
    private AIFunction _factoryTool = null!;
    private AIFunction _vitreousTool = null!;
    private AIFunctionArguments _arguments = null!;

    [GlobalSetup]
    public void Setup()
    {
        var services = new ServiceCollection();
        services.AddVitreousHandlers();
        services.AddVitreousAgentTools();
        _provider = services.BuildServiceProvider();

        _vitreousTool = _provider.GetRequiredService<IVitreousAgentTools>().Tools.Single(t => t.Name == "get_price");
        _factoryTool = AIFunctionFactory.Create(
            [Description("Gets the price of a product.")] ([Description("The product's stock keeping unit.")] string sku) => Prices.Lookup(sku),
            name: "get_price");

        // As a chat client passes them: JSON values parsed from the model's tool call.
        using var json = JsonDocument.Parse("""{"sku":"SKU-1"}""");
        _arguments = new AIFunctionArguments(json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone()));
    }

    [GlobalCleanup]
    public void Cleanup() => _provider.Dispose();

    [Benchmark(Baseline = true, Description = "AIFunctionFactory")]
    public ValueTask<object?> Factory() => _factoryTool.InvokeAsync(_arguments);

    [Benchmark(Description = "Vitreous agent tool")]
    public ValueTask<object?> Vitreous() => _vitreousTool.InvokeAsync(_arguments);
}
