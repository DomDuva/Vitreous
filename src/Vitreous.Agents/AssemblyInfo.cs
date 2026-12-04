using System.Diagnostics.CodeAnalysis;

// The agent tool API may change until Watchglass 0.2 has used it, so the 1.0.0 freeze does not
// cover it. Callers suppress VITAGENTS001 to opt in.
[assembly: Experimental(Vitreous.Agents.AgentToolDiagnostics.ExperimentalId)]
