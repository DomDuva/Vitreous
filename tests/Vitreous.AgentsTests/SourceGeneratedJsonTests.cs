using System.Text.Json.Serialization;

namespace Vitreous.AgentsTests;

/// <summary>
/// Tools configured with a source-generated JSON context only, as in a Native AOT app.
/// </summary>
public sealed class SourceGeneratedJsonTests
{
    private static ServiceProvider Create(Action<IServiceCollection> addTools)
    {
        var services = new ServiceCollection();
        services.AddSingleton<OrderStore>();
        services.AddScoped<ScopedMarker>();
        services.AddVitreousHandlersWithoutAgentTools();
        services.AddVitreousAgentTools(o => o.JsonSerializerOptions = new JsonSerializerOptions
        {
            TypeInfoResolver     = AgentsTestJsonContext.Default,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        addTools(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task CommandWithoutResult_NeedsOnlyTheRequestInTheContext()
    {
        using var provider = Create(s => s.AddVitreousAgentCommand<DeleteOrder>());

        var output = await provider.Tool("delete_order").Call(new { orderNumber = "SO-3" });

        output.GetRawText().Should().Be("""{"ok":true}""");
    }

    [Fact]
    public void TypeMissingFromTheContext_FailsAtStartupWithAHint()
    {
        using var provider = Create(s => s.AddVitreousAgentQuery<GetOrderQuery, OrderDto>());

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>()
            .WithMessage("*GetOrderQuery*VitreousAgentToolOptions.JsonSerializerOptions*JsonSerializerContext*");
    }
}

[JsonSerializable(typeof(DeleteOrder))]
internal sealed partial class AgentsTestJsonContext : JsonSerializerContext;
