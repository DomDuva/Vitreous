using System.Diagnostics.CodeAnalysis;

namespace Vitreous.Agents;

/// <summary>
/// The agent tools registered with <c>AddVitreousAgentTools</c>, ready to hand to Agent Framework
/// (<c>ChatOptions.Tools</c>) or any other Microsoft.Extensions.AI client.
/// </summary>
/// <remarks>
/// Tools that need approval (see <see cref="VitreousAgentToolOptions.RequireApprovalFor"/>) are
/// <see cref="ApprovalRequiredAIFunction"/> wrappers around a <see cref="VitreousAgentTool"/>.
/// </remarks>
public interface IVitreousAgentTools
{
    /// <summary>Every tool, ordered by name.</summary>
    IReadOnlyList<AIFunction> Tools { get; }

    /// <summary>The descriptors of every tool, ordered by name.</summary>
    IReadOnlyList<VitreousAgentToolDescriptor> Descriptors { get; }

    /// <summary>The tools whose descriptor matches <paramref name="predicate"/>, for example one risk level or tag.</summary>
    IReadOnlyList<AIFunction> GetTools(Func<VitreousAgentToolDescriptor, bool> predicate);

    /// <summary>Finds a tool by name.</summary>
    bool TryGetTool(string name, [NotNullWhen(true)] out AIFunction? tool);
}
