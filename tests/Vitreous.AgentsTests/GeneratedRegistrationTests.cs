using Vitreous.Agents.Internal;

namespace Vitreous.AgentsTests;

/// <summary>
/// The registrations the source generator writes into <c>AddVitreousHandlers()</c>: every
/// <see cref="AgentToolAttribute"/> message, with the doc comments read at build time.
/// </summary>
public sealed class GeneratedRegistrationTests
{
    private static ServiceProvider Generated()
    {
        var services = new ServiceCollection();
        services.AddSingleton<OrderStore>();
        services.AddScoped<ScopedMarker>();
        services.AddVitreousHandlers();
        services.AddVitreousAgentTools();
        return services.BuildServiceProvider();
    }

    // The reflection path: tools found by scanning, descriptions read from the XML documentation file.
    private static ServiceProvider Scanned()
    {
        var services = new ServiceCollection();
        services.AddSingleton<OrderStore>();
        services.AddScoped<ScopedMarker>();
        services.AddVitreousHandlersWithoutAgentTools();
        services.AddVitreousAgentTools(typeof(GeneratedRegistrationTests).Assembly);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddVitreousHandlers_RegistersEveryAgentTool()
    {
        using var provider = Generated();

        provider.GetRequiredService<IVitreousAgentTools>().Tools.Select(t => t.Name)
            .Should().Equal("connect_database", "delete_order", "explode", "get_order", "get_price", "get_quote", "scale_deployment", "ship_order", "wait_forever", "who_am_i");
    }

    [Fact]
    public void GeneratedDocs_MatchTheXmlDocumentationFile()
    {
        using var generated = Generated();
        using var scanned = Scanned();

        var expected = scanned.GetRequiredService<IVitreousAgentTools>().Descriptors;
        var actual = generated.GetRequiredService<IVitreousAgentTools>().Descriptors;

        actual.Select(d => (d.Name, d.Description, Schema: d.JsonSchema.GetRawText()))
            .Should().Equal(expected.Select(d => (d.Name, d.Description, Schema: d.JsonSchema.GetRawText())));

        // Not vacuous: the nested record's parameters have their descriptions.
        actual.Single(d => d.Name == "ship_order").JsonSchema
            .GetProperty("properties").GetProperty("destination").GetProperty("properties").GetProperty("country")
            .GetProperty("description").GetString().Should().Be("Two-letter ISO country code.");
    }

    [Fact]
    public void GeneratedDocs_ComeBeforeTheXmlFile_AndAfterTheAttributes()
    {
        var services = new ServiceCollection();
        services.AddVitreousHandlersWithoutAgentTools();
        services.AddVitreousAgentTools();
        GeneratedAgentTools.AddCommand<WhoAmICommand, CallInfo>(services, new GeneratedAgentToolDocs("Read at build time."));
        GeneratedAgentTools.AddCommand<DeleteOrder>(services, new GeneratedAgentToolDocs("Not used: the attribute has a description.")
            .Property(typeof(DeleteOrder), nameof(DeleteOrder.OrderNumber), "The order to delete."));
        using var provider = services.BuildServiceProvider();

        var tools = provider.GetRequiredService<IVitreousAgentTools>();

        tools.Descriptors.Single(d => d.Name == "who_am_i").Description.Should().Be("Read at build time.");
        var delete = tools.Descriptors.Single(d => d.Name == "delete_order");
        delete.Description.Should().Be("Deletes an order permanently.");
        delete.JsonSchema.GetProperty("properties").GetProperty("orderNumber").GetProperty("description").GetString()
            .Should().Be("The order to delete.");
    }
}
