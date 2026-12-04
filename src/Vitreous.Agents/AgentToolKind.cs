namespace Vitreous.Agents;

/// <summary>The kind of message an agent tool sends.</summary>
public enum AgentToolKind
{
    /// <summary>An <see cref="ICommand"/> or <see cref="ICommand{TResult}"/>.</summary>
    Command = 0,

    /// <summary>An <see cref="IQuery{TResult}"/>.</summary>
    Query = 1,
}
