using System.Diagnostics;
using System.Text.RegularExpressions;
using Styly.Testing;

namespace Styly.Diagnostics;

/// <summary>Build, optionally fix, then verify without silently reverting user files.</summary>
public sealed class DiagnosticOperation
{
    private readonly Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> _execute;

    public DiagnosticOperation(Func<IEnumerable<string>, CancellationToken, Task<SdkResult>> execute)
    {
        _execute = execute;
    }

    public async Task<DiagnosticRunResult> RunAsync(string path, bool fix, CancellationToken cancellationToken, Styly.Core.DiagnosticOptions? options = null, IEnumerable<string>? onlyRuleIds = null, IEnumerable<string>? includeFiles = null, Action<DiagnosticProgress>? progress = null)
    {
        options ??= new();
        SupportedDiagnostics.ValidateOptions(options);
        // Validates `--only` before any build/fix runs, so an unknown or
        // non-fixable rule can never modify sources. Materialize it once:
        // callers may pass a lazy sequence.
        string[] only = SupportedDiagnostics.NormalizeOnly(onlyRuleIds).ToArray();
        IReadOnlyList<string> fixIds = SupportedDiagnostics.EnabledFixes(options, only);
        string[] includes = includeFiles?.ToArray() ?? [];
        SdkResult before = await ExecuteStepAsync(DiagnosticStage.Build, SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        if (!fix || before.ExitCode != 0 || fixIds.Count == 0)
        {
            return Result(before, options, only);
        }

        SdkResult fixedResult = await ExecuteStepAsync(DiagnosticStage.ApplySdkFixes,
            SdkDiagnostics.FixArguments(path, fixIds, includes), cancellationToken, progress,
            string.Join(", ", fixIds));
        string output = before.Output + Environment.NewLine + fixedResult.Output;
        if (fixedResult.ExitCode != 0)
        {
            const string fixFailedNote = "SDK fix failed. Some files may have changed; review your diff before continuing.";
            return new DiagnosticRunResult(2, output + Environment.NewLine + fixFailedNote,
                SupportedDiagnostics.EnabledFindings(before.Output, options, only)) { Note = fixFailedNote };
        }

        SdkResult after = await ExecuteStepAsync(DiagnosticStage.Verify, SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        string? fallbackNote = null;
        int nativeFixedCount = 0;
        if (fixIds.Any(id => string.Equals(id, "xUnit1051", StringComparison.OrdinalIgnoreCase)))
        {
            (after, fallbackNote, nativeFixedCount) = await ApplyTestCancellationTokenFallbackAsync(
                path, after, includes, cancellationToken, progress);
        }

        DiagnosticRunResult result = Result(after, options, only);
        output += Environment.NewLine + after.Output;
        if (fallbackNote is not null)
        {
            output += Environment.NewLine + fallbackNote;
        }

        string? note = fallbackNote;
        if (after.ExitCode != 0)
        {
            const string failedBuild = "Post-fix build failed. Changes were not reverted; review your diff.";
            output += Environment.NewLine + failedBuild;
            note = note is null ? failedBuild : note + Environment.NewLine + failedBuild;
        }

        return result with { Output = output, Note = note, NativeXunit1051FixedCount = nativeFixedCount };
    }

    // SDK output is buffered for parsing. Report each step as it starts so
    // the CLI can animate a spinner even if MSBuild or dotnet format is silent.
    // No percentage is inferred: the SDK does not expose a reliable total.
    private async Task<SdkResult> ExecuteStepAsync(DiagnosticStage stage, IEnumerable<string> arguments,
        CancellationToken cancellationToken, Action<DiagnosticProgress>? progress, string? detail = null)
    {
        if (progress is null)
            return await _execute(arguments, cancellationToken);

        Stopwatch elapsed = Stopwatch.StartNew();
        progress(new(stage, DiagnosticProgressState.Started, elapsed.Elapsed, Detail: detail));
        try
        {
            SdkResult result = await _execute(arguments, cancellationToken);
            progress(new(stage, DiagnosticProgressState.Finished, elapsed.Elapsed, result.ExitCode, detail));
            return result;
        }
        catch
        {
            progress(new(stage, DiagnosticProgressState.Finished, elapsed.Elapsed, ExitCode: -1, Detail: detail));
            throw;
        }
    }

    // `dotnet format analyzers` batch-applies analyzer fixes through each
    // fixer's FixAllProvider. xunit's xUnit1051 fixer has been observed to
    // leave every finding unchanged that way ("Unable to fix xUnit1051" at
    // normal verbosity), depending on the referenced xunit.analyzers version
    // and SDK. When xUnit1051 findings remain after the SDK step, build each
    // affected project once more with a SARIF error log (exact spans) and
    // apply Styly's conservative native rewrite at those spans, then rebuild
    // so reported findings/exit code reflect the final sources.
    private async Task<(SdkResult Build, string? Note, int FixedCount)> ApplyTestCancellationTokenFallbackAsync(
        string path, SdkResult after, string[] includes, CancellationToken cancellationToken, Action<DiagnosticProgress>? progress)
    {
        string[] locatedFiles = LocatedTestCancellationTokenFiles(after.Output)
            .Where(file => TestCancellationTokenFixer.IsIncluded(file, includes))
            .ToArray();
        if (locatedFiles.Length == 0)
            return (after, null, 0);

        int fixedCount = 0;
        int sarifSites = 0;
        int skippedNamedArguments = 0;
        int skippedUnmatched = 0;
        foreach (string projectFile in locatedFiles
            .Select(FindProjectFile)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray())
        {
            (int projectFixed, int projectSites, int projectNamed, int projectUnmatched) =
                await ApplyNativeTestCancellationTokenFixesAsync(projectFile, cancellationToken, progress);
            fixedCount += projectFixed;
            sarifSites += projectSites;
            skippedNamedArguments += projectNamed;
            skippedUnmatched += projectUnmatched;
        }

        if (fixedCount == 0)
        {
            string reason = sarifSites == 0
                ? "no xUnit1051 sites in the SARIF log"
                : skippedNamedArguments > 0
                    ? $"{skippedNamedArguments} call site(s) use named arguments"
                    : $"{skippedUnmatched} site(s) did not match an invocation";
            return (after, $"xUnit1051: native fallback fixed none ({reason}). Use an IDE fix for remaining sites.", 0);
        }

        string skippedNote = skippedNamedArguments > 0
            ? $" {skippedNamedArguments} named-argument call site(s) still need an IDE fix."
            : string.Empty;
        SdkResult rebuilt = await ExecuteStepAsync(DiagnosticStage.VerifyNativeFixes,
            SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        return (rebuilt,
            $"Native xUnit1051 fallback: fixed {fixedCount} call site(s).{skippedNote} Review the diff and run tests.",
            fixedCount);
    }

    private async Task<(int Fixed, int Sites, int SkippedNamedArguments, int SkippedUnmatched)> ApplyNativeTestCancellationTokenFixesAsync(
        string projectFile, CancellationToken cancellationToken, Action<DiagnosticProgress>? progress)
    {
        string sarifPath = Path.Combine(Path.GetTempPath(), $"styly-xunit1051-{Guid.NewGuid():N}.sarif");
        string projectDirectory = Path.GetDirectoryName(Path.GetFullPath(projectFile)) ?? Directory.GetCurrentDirectory();
        int fixedCount = 0;
        int siteCount = 0;
        int skippedNamedArguments = 0;
        int skippedUnmatched = 0;
        try
        {
            // The build may exit nonzero (e.g. warnings treated as errors);
            // the SARIF error log is what matters, and it is only produced
            // when compilation/analyzers actually ran.
            _ = await ExecuteStepAsync(DiagnosticStage.LocateXunit1051,
                SdkDiagnostics.SarifBuildArguments(projectFile, sarifPath), cancellationToken, progress,
                Path.GetFileName(projectFile));
            if (File.Exists(sarifPath))
            {
                string sarif = await File.ReadAllTextAsync(sarifPath, cancellationToken);
                IReadOnlyList<CancellationTokenFixSite> sites = TestCancellationTokenFixer.ParseSarif(sarif);
                siteCount = sites.Count;
                foreach (var sitesForFile in sites.GroupBy(
                    site => Path.IsPathRooted(site.FilePath)
                        ? Path.GetFullPath(site.FilePath)
                        : Path.GetFullPath(Path.Combine(projectDirectory, site.FilePath)),
                    StringComparer.OrdinalIgnoreCase))
                {
                    TokenFixFileResult result = TestCancellationTokenFixer.ApplyToFile(sitesForFile.Key, sitesForFile.ToArray());
                    fixedCount += result.FixedCount;
                    skippedNamedArguments += result.SkippedNamedArguments;
                    skippedUnmatched += result.SkippedUnmatched;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Keep any fixes already applied; the caller rebuilds and
            // reports whatever findings remain.
        }
        finally
        {
            try
            {
                if (File.Exists(sarifPath))
                    File.Delete(sarifPath);
            }
            catch (IOException)
            {
                // Best-effort temp-file cleanup.
            }
        }

        return (fixedCount, siteCount, skippedNamedArguments, skippedUnmatched);
    }

    private static readonly Regex LocatedTestCancellationTokenPattern = new(
        @"(?<file>.+?)\(\d+,\d+\):\s*(?:warning|error)\s+xUnit1051\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    private static string[] LocatedTestCancellationTokenFiles(string buildOutput)
    {
        List<string> files = [];
        foreach (Match match in LocatedTestCancellationTokenPattern.Matches(buildOutput))
        {
            string file = match.Groups["file"].Value.Trim();
            if (file.Length > 0)
                files.Add(file);
        }

        return files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string? FindProjectFile(string sourceFile)
    {
        string? directory;
        try
        {
            directory = Path.GetDirectoryName(Path.GetFullPath(sourceFile));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        while (directory is not null)
        {
            string[] projects;
            try
            {
                projects = Directory.GetFiles(directory, "*.csproj");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }

            if (projects.Length > 0)
                return projects.OrderBy(project => project, StringComparer.Ordinal).First();

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }

    private static DiagnosticRunResult Result(SdkResult build, Styly.Core.DiagnosticOptions options, IEnumerable<string>? onlyRuleIds = null)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(build.Output, options, onlyRuleIds);
        int exitCode = build.ExitCode != 0 ? 2 : findings.Count == 0 ? 0 : 1;
        return new(exitCode, build.Output, findings);
    }
}
