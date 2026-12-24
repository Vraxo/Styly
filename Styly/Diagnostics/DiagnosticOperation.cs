namespace Styly.Diagnostics;

/// <summary>Build, optionally fix, then verify without silently reverting user files.</summary>
public sealed class DiagnosticOperation
{
    private readonly Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> _execute;

    public DiagnosticOperation(Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> execute)
    {
        _execute = execute;
    }

    public async Task<DiagnosticRunResult> RunAsync(string path, bool fix, CancellationToken cancellationToken, Styly.Core.DiagnosticOptions? options = null, IEnumerable<string>? onlyRuleIds = null, IEnumerable<string>? includeFiles = null)
    {
        options ??= new();
        SupportedDiagnostics.ValidateOptions(options);
        // Validates `--only` before any build/fix runs, so an unknown or
        // non-fixable rule can never modify sources. Materialize it once:
        // callers may pass a lazy sequence.
        string[] only = SupportedDiagnostics.NormalizeOnly(onlyRuleIds).ToArray();
        IReadOnlyList<string> fixIds = SupportedDiagnostics.EnabledFixes(options, only);
        string[] includes = includeFiles?.ToArray() ?? [];
        SdkResult before = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        if (!fix || before.ExitCode != 0 || fixIds.Count == 0)
        {
            return Result(before, options, only);
        }

        SdkResult fixedResult = await _execute(SdkDiagnostics.FixArguments(path, fixIds, includes), cancellationToken);
        string output = before.Output + Environment.NewLine + fixedResult.Output;
        if (fixedResult.ExitCode != 0)
        {
            return new(2, output + Environment.NewLine +
                "SDK fix failed. Some files may have changed; review your diff before continuing.",
                SupportedDiagnostics.EnabledFindings(before.Output, options, only));
        }

        SdkResult after = await _execute(SdkDiagnostics.BuildArguments(path), cancellationToken);
        DiagnosticRunResult result = Result(after, options, only);
        output += Environment.NewLine + after.Output;
        if (after.ExitCode != 0)
        {
            output += Environment.NewLine + "Post-fix build failed. Changes were not reverted; review your diff.";
        }
        return result with { Output = output };
    }

    private static DiagnosticRunResult Result(SdkResult build, Styly.Core.DiagnosticOptions options, IEnumerable<string>? onlyRuleIds = null)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(build.Output, options, onlyRuleIds);
        int exitCode = build.ExitCode != 0 ? 2 : findings.Count == 0 ? 0 : 1;
        return new(exitCode, build.Output, findings);
    }
}
