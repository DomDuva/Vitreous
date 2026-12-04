namespace Vitreous.AgentsTests;

public sealed class ApprovalTests
{
    [Fact]
    public void ByDefault_WriteAndDestructiveToolsNeedApproval()
    {
        using var provider = TestHost.Create();

        provider.Tool("get_order").Should().NotBeOfType<ApprovalRequiredAIFunction>();
        provider.Tool("ship_order").Should().BeOfType<ApprovalRequiredAIFunction>();
        provider.Tool("delete_order").Should().BeOfType<ApprovalRequiredAIFunction>();

        var descriptors = provider.GetRequiredService<IVitreousAgentTools>().Descriptors.ToDictionary(d => d.Name);
        descriptors["get_order"].RequiresApproval.Should().BeFalse();
        descriptors["ship_order"].RequiresApproval.Should().BeTrue();
    }

    [Fact]
    public void RequireApprovalFor_CanTrustWriteTools()
    {
        using var provider = TestHost.Create(o => o.RequireApprovalFor.Remove(ToolRisk.Write));

        provider.Tool("ship_order").Should().NotBeOfType<ApprovalRequiredAIFunction>();
        provider.Tool("delete_order").Should().BeOfType<ApprovalRequiredAIFunction>();
    }

    [Fact]
    public void RequireApprovalFor_CanRequireApprovalForReads()
    {
        using var provider = TestHost.Create(o => o.RequireApprovalFor.Add(ToolRisk.Read));

        provider.Tool("get_order").Should().BeOfType<ApprovalRequiredAIFunction>();
    }

    [Fact]
    public void UnattendedDestructive_FailsAtStartupUnlessAllowed()
    {
        using var provider = TestHost.Create(o => o.RequireApprovalFor.Clear());

        var resolve = () => provider.GetRequiredService<IVitreousAgentTools>();

        resolve.Should().Throw<InvalidOperationException>().WithMessage("*AllowUnattendedDestructive*");
    }

    [Fact]
    public void UnattendedDestructive_WhenAllowed_RunsWithoutApprovalAndLogsAWarning()
    {
        var logs = new CapturingLoggerFactory();
        using var provider = TestHost.Create(
            o =>
            {
                o.RequireApprovalFor.Clear();
                o.AllowUnattendedDestructive = true;
            },
            logs);

        provider.Tool("delete_order").Should().NotBeOfType<ApprovalRequiredAIFunction>();
        logs.Entries.Should().ContainSingle(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning)
            .Which.Message.Should().Contain("delete_order");
    }
}
