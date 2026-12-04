namespace Vitreous.Agents;

/// <summary>
/// How much harm an agent tool can do. The risk level decides whether a call needs approval
/// (see <see cref="VitreousAgentToolOptions.RequireApprovalFor"/>).
/// </summary>
public enum ToolRisk
{
    /// <summary>Reads data and changes nothing. The default for queries.</summary>
    Read = 0,

    /// <summary>Changes state in a way that can be undone. The default for commands.</summary>
    Write = 1,

    /// <summary>Changes state in a way that cannot be undone, such as deleting data.</summary>
    Destructive = 2,
}
