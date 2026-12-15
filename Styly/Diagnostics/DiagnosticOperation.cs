namespace Styly.Diagnostics;

/// <summary>Build, optionally fix, then verify without silently reverting user files.</summary>
public sealed class DiagnosticOperation
{
    private readonly Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> _execute;

    public DiagnosticOperation(Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> execute)
    {
        _execute = execute;
    }

    public async Task<DiagnosticRunResult> RunAsync(string path, bool fix, CancellationToken cancellationToken, Styly.Core.DiagnosticOptions? options = null)
    {
        options ??= new();
        SupportedDiagnostics.ValidateOptions(options);
        IReadOnlyList<string> fixIds = SupportedDiagnostics.EnabledFixes(options);
        SdkResult before = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        if (!fix || before.ExitCode != 0 || fixIds.Count == 0)
        {
            return Result(before, options);
        }

        SdkResult fixedResult = await _execute(SdkDiagnostics.FixArguments(path, fixIds), cancellationToken);
        string output = before.Output + Environment.NewLine + fixedResult.Output;
        if (fixedResult.ExitCode != 0)
        {
            return new(2, output + Environment.NewLine +
                "SDK fix failed. Some files may have changed; review your diff before continuing.",
                SupportedDiagnostics.EnabledFindings(before.Output, options));
        }

        SdkResult after = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        DiagnosticRunResult result = Result(after, options);
        output += Environment.NewLine + after.Output;
        if (after.ExitCode != 0)
        {
            output += Environment.NewLine + "Post-fix build failed. Changes were not reverted; review your diff.";
        }
        return result with { Output = output };
    }

    private static DiagnosticRunResult Result(SdkResult build, Styly.Core.DiagnosticOptions options)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(build.Output, options);
        int exitCode = build.ExitCode != 0 ? 2 : findings.Count == 0 ? 0 : 1;
        return new(exitCode, build.Output, findings);
    }
}
