using Vitreous.Agents.Internal;

namespace Vitreous.AgentsTests;

public sealed class DescriptorTests
{
    private static IVitreousAgentTools Tools(Action<VitreousAgentToolOptions>? configure = null) =>
        TestHost.Create(configure).GetRequiredService<IVitreousAgentTools>();

    private static VitreousAgentToolDescriptor Descriptor(string name) =>
        Tools().Descriptors.Single(d => d.Name == name);

    [Fact]
    public void Scan_FindsEveryAgentToolAndNothingElse()
    {
        Tools().Descriptors.Select(d => d.Name).Should().Equal(
            "connect_database", "delete_order", "explode", "get_order", "get_price", "get_quote",
            "scale_deployment", "ship_order", "wait_forever", "who_am_i");
    }

    [Theory]
    [InlineData(typeof(GetOrderQuery), "get_order")]
    [InlineData(typeof(ShipOrderCommand), "ship_order")]
    [InlineData(typeof(WhoAmICommand), "who_am_i")]
    [InlineData(typeof(Query), "query")]
    [InlineData(typeof(GetHTTPStatusQuery), "get_http_status")]
    [InlineData(typeof(K8sRestartCommand), "k8s_restart")]
    [InlineData(typeof(Generic<int>), "generic")]
    public void FromType_IsSnakeCaseWithoutTheSuffix(Type type, string expected)
    {
        ToolNames.FromType(type).Should().Be(expected);
    }

    [Theory]
    [InlineData("get_order", true)]
    [InlineData("Get-Order2", true)]
    [InlineData("", false)]
    [InlineData("orders.cancel", false)]
    [InlineData("get order", false)]
    public void IsValid_AllowsLettersDigitsUnderscoresAndHyphens(string name, bool expected)
    {
        ToolNames.IsValid(name).Should().Be(expected);
        ToolNames.IsValid(new string('a', 64)).Should().BeTrue();
        ToolNames.IsValid(new string('a', 65)).Should().BeFalse();
    }

    [Fact]
    public void Risk_DefaultsToReadForQueriesAndWriteForCommands()
    {
        var tools = Tools().Descriptors.ToDictionary(d => d.Name);

        tools["get_order"].Risk.Should().Be(ToolRisk.Read);
        tools["ship_order"].Risk.Should().Be(ToolRisk.Write);
        tools["delete_order"].Risk.Should().Be(ToolRisk.Destructive);
        tools["who_am_i"].Risk.Should().Be(ToolRisk.Read, "the attribute sets it on a command");
    }

    [Fact]
    public void Descriptor_DescribesTheMessage()
    {
        var ship = Descriptor("ship_order");

        ship.RequestType.Should().Be(typeof(ShipOrderCommand));
        ship.ResultType.Should().Be(typeof(ShipmentDto));
        ship.Kind.Should().Be(AgentToolKind.Command);
        ship.Tags.Should().Equal("orders", "shipping");
        ship.SupportsDryRun.Should().BeFalse();

        var delete = Descriptor("delete_order");
        delete.ResultType.Should().Be(typeof(Unit));
        delete.Tags.Should().BeEmpty();

        Descriptor("get_order").Kind.Should().Be(AgentToolKind.Query);
    }

    [Fact]
    public void Description_ComesFromTheAttributeElseTheXmlSummary()
    {
        Descriptor("delete_order").Description.Should().Be("Deletes an order permanently.");
        Descriptor("get_order").Description.Should().Be("Gets an order by its number.");
    }

    [Fact]
    public void Schema_UsesCamelCaseXmlDocsDefaultsAndRequired()
    {
        var schema = Descriptor("get_order").JsonSchema;

        schema.GetProperty("type").GetString().Should().Be("object");
        var properties = schema.GetProperty("properties");
        properties.GetProperty("orderNumber").GetProperty("type").GetString().Should().Be("string");
        properties.GetProperty("orderNumber").GetProperty("description").GetString().Should().Be("The order number, like SO-1001.");
        properties.GetProperty("includeLines").GetProperty("default").GetBoolean().Should().BeFalse();
        properties.GetProperty("includeLines").GetProperty("description").GetString().Should().Be("Whether to include the order lines.");
        schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Should().Equal("orderNumber");
    }

    [Fact]
    public void Schema_DescribesNestedRecordsNullablesAndEnums()
    {
        var properties = Descriptor("ship_order").JsonSchema.GetProperty("properties");

        var destination = properties.GetProperty("destination");
        destination.GetProperty("description").GetString().Should().Be("Where to ship it.");
        destination.GetProperty("properties").GetProperty("country").GetProperty("description").GetString()
            .Should().Be("Two-letter ISO country code.");
        destination.GetProperty("required").EnumerateArray().Select(e => e.GetString()).Should().Equal("street", "country");

        properties.GetProperty("note").GetProperty("type").EnumerateArray().Select(e => e.GetString())
            .Should().BeEquivalentTo("string", "null");

        properties.GetProperty("speed").GetProperty("enum").EnumerateArray().Select(e => e.GetString())
            .Should().Equal("Standard", "Express");
    }

    [Fact]
    public void Tool_ExposesTheDescriptorAndRiskThroughTheApprovalWrapper()
    {
        var tool = TestHost.Create().Tool("delete_order");

        tool.Should().BeOfType<ApprovalRequiredAIFunction>();
        tool.GetService<VitreousAgentTool>()!.Descriptor.RequestType.Should().Be(typeof(DeleteOrder));
        tool.AdditionalProperties[VitreousAgentTool.RiskPropertyKey].Should().Be("destructive");
        tool.AdditionalProperties[VitreousAgentTool.DryRunPropertyKey].Should().Be(false);
        tool.Description.Should().Be("Deletes an order permanently.");
    }

    [Fact]
    public void GetTools_FiltersByDescriptor()
    {
        var tools = Tools();

        tools.GetTools(d => d.Risk == ToolRisk.Read).Select(t => t.Name)
            .Should().Equal("connect_database", "explode", "get_order", "get_price", "get_quote", "wait_forever", "who_am_i");
        tools.GetTools(d => d.Tags.Contains("shipping")).Select(t => t.Name).Should().Equal("ship_order");
        tools.TryGetTool("missing", out _).Should().BeFalse();
    }

    // Only the type names matter here, so no message interfaces (they would need handlers).
    private sealed class Query;
    private sealed class GetHTTPStatusQuery;
    private sealed class K8sRestartCommand;
    private sealed class Generic<T>;
}
