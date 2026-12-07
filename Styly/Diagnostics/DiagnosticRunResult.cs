namespace Styly.Diagnostics;

public sealed record DiagnosticRunResult(int ExitCode, string Output, IReadOnlyList<DiagnosticFinding> Findings);
