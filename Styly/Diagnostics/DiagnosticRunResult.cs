namespace Styly.Diagnostics;

public sealed record DiagnosticRunResult(int ExitCode, string Output, IReadOnlyList<DiagnosticFinding> Findings)
{
    /// <summary>A short outcome message; the full SDK log remains available in <see cref="Output"/>.</summary>
    public string? Note { get; init; }

    /// <summary>Call sites changed by Styly's xUnit1051 fallback (not SDK fixes).</summary>
    public int NativeXunit1051FixedCount { get; init; }

    /// <summary>Analyzer-reported xUnit1031 sites changed by Styly's native fixer.</summary>
    public int NativeXunit1031FixedCount { get; init; }

    /// <summary>In-scope xUnit1031 sites left unchanged as unsafe or unsupported.</summary>
    public int NativeXunit1031SkippedCount { get; init; }
}
