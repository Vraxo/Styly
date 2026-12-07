namespace Styly.Diagnostics;

/// <summary>Build, optionally fix, then verify without silently reverting user files.</summary>
public sealed class DiagnosticOperation
{
    private readonly Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> _execute;

    public DiagnosticOperation(Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> execute)
    {
        _execute = execute;
    }

    public async Task<DiagnosticRunResult> RunAsync(string path, bool fix, CancellationToken cancellationToken)
    {
        SdkResult before = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        if (!fix || before.ExitCode != 0)
        {
            return Result(before);
        }

        SdkResult fixedResult = await _execute(SdkDiagnostics.FixArguments(path), cancellationToken);
        string output = before.Output + Environment.NewLine + fixedResult.Output;
        if (fixedResult.ExitCode != 0)
        {
            return new(2, output + Environment.NewLine +
                "SDK fix failed. Some files may have changed; review your diff before continuing.",
                DiagnosticLog.Parse(before.Output));
        }

        SdkResult after = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        DiagnosticRunResult result = Result(after);
        output += Environment.NewLine + after.Output;
        if (after.ExitCode != 0)
        {
            output += Environment.NewLine + "Post-fix build failed. Changes were not reverted; review your diff.";
        }
        return result with { Output = output };
    }

    private static DiagnosticRunResult Result(SdkResult build)
    {
        IReadOnlyList<DiagnosticFinding> findings = DiagnosticLog.Parse(build.Output);
        int exitCode = build.ExitCode != 0 ? 2 : findings.Count == 0 ? 0 : 1;
        return new(exitCode, build.Output, findings);
    }
}
