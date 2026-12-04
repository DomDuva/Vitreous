using Vitreous.AgentsTests.InvalidTools;

namespace Vitreous.AgentsTests;

public sealed class RegistrationTests
{
    private static ServiceCollection Services()
    {
        var services = new ServiceCollection();
        services.AddSingleton<OrderStore>();
        services.AddScoped<ScopedMarker>();
        services.AddVitreousHandlersWithoutAgentTools();
        return services;
    }

    [Fact]
    public async Task ExplicitRegistration_WorksWithoutScanning()
    {
        var services = Services();
        services.AddVitreousAgentTools();
        services.AddVitreousAgentQuery<GetOrderQuery, OrderDto>();
        services.AddVitreousAgentCommand<ShipOrderCommand, ShipmentDto>();
        services.AddVitreousAgentCommand<DeleteOrder>();
        using var provider = services.BuildServiceProvider();

        var tools = provider.GetRequiredService<IVitreousAgentTools>();

        tools.Tools.Select(t => t.Name).Should().Equal("delete_order", "get_order", "ship_order");
        (await provider.Tool("get_order").Call(new { orderNumber = "SO-1001" })).GetProperty("total").GetDecimal().Should().Be(42.5m);
    }

    [Fact]
    public void SameMessageRegisteredTwice_IsOneTool()
    {
        var services = Services();
        services.AddVitreousAgentTools(typeof(RegistrationTests).Assembly);
        services.AddVitreousAgentQuery<GetOrderQuery, OrderDto>();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IVitreousAgentTools>().Tools.Should().HaveCount(10);
    }

    [Fact]
    public void Configure_AppliesEveryCallToTheSameOptions()
    {
        var services = Services();
        services.AddVitreousAgentTools(o => o.RequireApprovalFor.Remove(ToolRisk.Write));
        services.AddVitreousAgentTools(o => o.RequireApprovalFor.Add(ToolRisk.Read));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<VitreousAgentToolOptions>().RequireApprovalFor
            .Should().BeEquivalentTo([ToolRisk.Read, ToolRisk.Destructive]);
    }

    [Fact]
    public void DuplicateNames_FailWhenTheToolsAreResolved()
    {
        var services = Services();
        services.AddVitreousAgentTools();
        services.AddVitreousAgentQuery<GetOrder, string>();
        services.AddVitreousAgentQuery<FindOrderQuery, string>();
        using var provider = services.BuildServiceProvider();

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>().WithMessage("Two agent tools are named 'get_order'*");
    }

    [Fact]
    public void InvalidName_FailsWhenTheToolsAreResolved()
    {
        var services = Services();
        services.AddVitreousAgentTools();
        services.AddVitreousAgentCommand<CancelOrderCommand>();
        using var provider = services.BuildServiceProvider();

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>().WithMessage("'orders.cancel'*not a valid agent tool name*");
    }

    [Fact]
    public void MessageWithoutTheAttribute_FailsWhenTheToolsAreResolved()
    {
        var services = Services();
        services.AddVitreousAgentTools();
        services.AddVitreousAgentQuery<PlainQuery, int>();
        using var provider = services.BuildServiceProvider();

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>().WithMessage("*has no [AgentTool] attribute*");
    }

    [Fact]
    public void Scan_RejectsAttributeOnANotification()
    {
        var scan = () => Services().AddVitreousAgentTools(typeof(OrderShipped).Assembly);

        scan.Should().Throw<InvalidOperationException>().WithMessage("*OrderShipped*Notifications and stream queries cannot be agent tools*");
    }

    [Fact]
    public void Scan_WithoutAssemblies_Fails()
    {
        var scan = () => Services().AddVitreousAgentTools(o => { });
        var scanNone = () => Services().AddVitreousAgentTools(configure: null, []);

        scan.Should().NotThrow("this overload only registers the registry");
        scanNone.Should().Throw<InvalidOperationException>().WithMessage("*no assemblies*");
    }
}
