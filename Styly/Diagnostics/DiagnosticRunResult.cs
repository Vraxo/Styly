namespace Styly.Diagnostics;

public sealed record DiagnosticRunResult(int ExitCode, string Output, IReadOnlyList<DiagnosticFinding> Findings)
{
    /// <summary>A short outcome message; the full SDK log remains available in <see cref="Output"/>.</summary>
    public string? Note { get; init; }
}
