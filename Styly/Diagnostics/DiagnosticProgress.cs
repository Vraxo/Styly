namespace Styly.Diagnostics;

/// <summary>Steps in a live diagnostic check or fix. No percentage is reported because SDK work is not measurable in advance.</summary>
public enum DiagnosticStage
{
    Build,
    ApplySdkFixes,
    Verify,
    LocateXunit1051,
    LocateXunit1031,
    InspectTargetFramework,
    ApplyNativeXunit1031,
    VerifyNativeFixes
}

public enum DiagnosticProgressState
{
    Started,
    Finished
}

/// <summary>Progress emitted while an SDK step is running; <see cref="ExitCode"/> is set when it finishes.</summary>
public sealed record DiagnosticProgress(
    DiagnosticStage Stage,
    DiagnosticProgressState State,
    TimeSpan Elapsed,
    int? ExitCode = null,
    string? Detail = null);
