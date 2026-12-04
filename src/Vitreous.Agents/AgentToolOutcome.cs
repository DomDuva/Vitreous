namespace Vitreous.Agents;

/// <summary>How an agent tool call ended, as recorded in <see cref="AgentToolAuditEntry.Outcome"/>.</summary>
public enum AgentToolOutcome
{
    /// <summary>The handler returned a success.</summary>
    Succeeded = 0,

    /// <summary>The handler returned an error, such as a validation or not-found error.</summary>
    Failed = 1,

    /// <summary>The arguments did not fit the message, so the handler did not run.</summary>
    InvalidArguments = 2,

    /// <summary>The call was over a budget (<see cref="AgentToolBudget"/>), so the handler did not run.</summary>
    BudgetExceeded = 3,

    /// <summary>The handler or a behavior threw an exception.</summary>
    Faulted = 4,

    /// <summary>The call was canceled.</summary>
    Canceled = 5,
}
