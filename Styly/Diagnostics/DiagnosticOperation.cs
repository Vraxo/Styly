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

    public async Task<DiagnosticRunResult> RunAsync(string path, bool fix, CancellationToken cancellationToken, Core.DiagnosticOptions? options = null, IEnumerable<string>? onlyRuleIds = null, IEnumerable<string>? includeFiles = null, Action<DiagnosticProgress>? progress = null)
    {
        options ??= new();
        SupportedDiagnostics.ValidateOptions(options);
        // Validates `--only` before any build/fix runs, so an unknown or
        // non-fixable rule can never modify sources. Materialize it once:
        // callers may pass a lazy sequence.
        string[] only = [.. SupportedDiagnostics.NormalizeOnly(onlyRuleIds)];
        IReadOnlyList<string> fixIds = SupportedDiagnostics.EnabledFixes(options, only);
        string[] includes = includeFiles?.ToArray() ?? [];
        SdkResult before = await ExecuteStepAsync(DiagnosticStage.Build, SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        if (!fix || before.ExitCode != 0 || fixIds.Count == 0)
        {
            return Result(before, options, only);
        }

        // xUnit1031 has no upstream code-fix provider. Never pass it (or an
        // empty --diagnostics list) to dotnet format: either could apply
        // unrelated fixes rather than the requested native rule.
        string[] sdkFixIds = [.. fixIds.Where(id => SupportedDiagnostics.Rules[id].OfferSdkFix)];
        string output = before.Output;
        SdkResult after = before;
        if (sdkFixIds.Length > 0)
        {
            SdkResult fixedResult = await ExecuteStepAsync(DiagnosticStage.ApplySdkFixes,
                SdkDiagnostics.FixArguments(path, sdkFixIds, includes), cancellationToken, progress,
                string.Join(", ", sdkFixIds));
            output += Environment.NewLine + fixedResult.Output;
            if (fixedResult.ExitCode != 0)
            {
                const string fixFailedNote = "SDK fix failed. Some files may have changed; review your diff before continuing.";
                return new DiagnosticRunResult(2, output + Environment.NewLine + fixFailedNote,
                    SupportedDiagnostics.EnabledFindings(before.Output, options, only))
                { Note = fixFailedNote };
            }
            after = await ExecuteStepAsync(DiagnosticStage.Verify,
                SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        }

        List<string> notes = [];
        int native1051 = 0;
        int native1031 = 0;
        int skipped1031 = 0;
        // Pass xUnit1051 through the SDK first. Its fallback may add a test
        // token to Wait(timeout), which the xUnit1031 rewrite then preserves.
        if (fixIds.Contains("xUnit1051", StringComparer.OrdinalIgnoreCase))
        {
            var (Build, Note, FixedCount) = await ApplyTestCancellationTokenFallbackAsync(
                path, after, includes, cancellationToken, progress);
            after = Build;
            native1051 = FixedCount;
            if (Note is not null)
            {
                notes.Add(Note);
            }
        }

        if (after.ExitCode == 0 && fixIds.Contains("xUnit1031", StringComparer.OrdinalIgnoreCase))
        {
            var (Build, Note, FixedCount, SkippedCount) = await ApplyBlockingTaskFixesAsync(
                path, after, includes, cancellationToken, progress);
            after = Build;
            native1031 = FixedCount;
            skipped1031 = SkippedCount;
            if (Note is not null)
            {
                notes.Add(Note);
            }
        }

        DiagnosticRunResult result = Result(after, options, only);
        if (sdkFixIds.Length > 0 || native1051 > 0 || native1031 > 0)
        {
            output += Environment.NewLine + after.Output;
        }

        if (after.ExitCode != 0)
        {
            const string failedBuild = "Post-fix build failed. Changes were not reverted; review your diff.";
            notes.Add(failedBuild);
        }
        if (notes.Count > 0)
        {
            output += Environment.NewLine + string.Join(Environment.NewLine, notes);
        }

        return result with
        {
            Output = output,
            Note = notes.Count > 0 ? string.Join(Environment.NewLine, notes) : null,
            NativeXunit1051FixedCount = native1051,
            NativeXunit1031FixedCount = native1031,
            NativeXunit1031SkippedCount = skipped1031
        };
    }

    // SDK output is buffered for parsing. Report each step as it starts so
    // the CLI can animate a spinner even if MSBuild or dotnet format is silent.
    // No percentage is inferred: the SDK does not expose a reliable total.
    private async Task<SdkResult> ExecuteStepAsync(DiagnosticStage stage, IEnumerable<string> arguments,
        CancellationToken cancellationToken, Action<DiagnosticProgress>? progress, string? detail = null)
    {
        if (progress is null)
        {
            return await _execute(arguments, cancellationToken);
        }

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

    private static readonly Regex NetWaitAsyncFramework = new(
        @"^net(?<major>\d+)\.\d+(?:-[a-zA-Z0-9.-]+)?$",
        RegexOptions.CultureInvariant);

    private async Task<(SdkResult Build, string? Note, int FixedCount, int SkippedCount)> ApplyBlockingTaskFixesAsync(
        string path, SdkResult build, string[] includes, CancellationToken cancellationToken, Action<DiagnosticProgress>? progress)
    {
        string workspace = Directory.Exists(path) ? Path.GetFullPath(path)
            : Path.GetDirectoryName(Path.GetFullPath(path)) ?? Directory.GetCurrentDirectory();
        var warnings = BlockingTaskFixer.ParseBuildWarnings(build.Output)
            .Select(warning => (File: ResolveSourcePath(warning.FilePath, workspace), warning.Line, warning.Column))
            .Where(warning => warning.File is not null && TestCancellationTokenFixer.IsIncluded(warning.File, includes, workspace))
            .Distinct()
            .ToArray();
        if (warnings.Length == 0)
        {
            return (build, null, 0, 0);
        }

        // The ordinary build identifies files/projects; only locations from
        // the affected project's fresh SARIF log may authorize an edit.
        var warningPositions = warnings.GroupBy(warning => warning.File!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key,
                group => group.Select(warning => (warning.Line, warning.Column)).ToHashSet(),
                StringComparer.OrdinalIgnoreCase);
        int fixedCount = 0;
        foreach (string projectFile in warningPositions.Keys.Select(FindProjectFile)
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string projectDirectory = Path.GetDirectoryName(Path.GetFullPath(projectFile))!;
            string sarifPath = Path.Combine(Path.GetTempPath(), $"styly-xunit1031-{Guid.NewGuid():N}.sarif");
            try
            {
                _ = await ExecuteStepAsync(DiagnosticStage.LocateXunit1031,
                    SdkDiagnostics.SarifBuildArguments(projectFile, sarifPath), cancellationToken,
                    progress, Path.GetFileName(projectFile));
                if (!File.Exists(sarifPath))
                {
                    continue;
                }

                IReadOnlyList<BlockingTaskFixSite> sites = BlockingTaskFixer.ParseSarif(
                    await File.ReadAllTextAsync(sarifPath, cancellationToken));
                bool? supportsWaitAsync = null;
                foreach (var group in sites.GroupBy(site => ResolveSourcePath(site.FilePath, projectDirectory),
                    StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (group.Key is null || !warningPositions.TryGetValue(group.Key, out var positions))
                    {
                        continue;
                    }

                    // Do not convert part of a test if the SARIF build omitted
                    // one of its warnings or the file changed between builds.
                    BlockingTaskFixSite[] fileSites = [.. group.Where(site =>
                        positions.Contains((site.StartLine, site.StartColumn))).Distinct()];
                    if (fileSites.Length != positions.Count)
                    {
                        continue;
                    }

                    if (supportsWaitAsync is null)
                    {
                        SdkResult framework = await ExecuteStepAsync(DiagnosticStage.InspectTargetFramework,
                            SdkDiagnostics.TargetFrameworkArguments(projectFile), cancellationToken, progress);
                        supportsWaitAsync = SupportsWaitAsync(framework);
                    }

                    Stopwatch elapsed = Stopwatch.StartNew();
                    progress?.Invoke(new(DiagnosticStage.ApplyNativeXunit1031,
                        DiagnosticProgressState.Started, elapsed.Elapsed, Detail: Path.GetFileName(group.Key)));
                    BlockingTaskFixFileResult fileResult;
                    try
                    {
                        fileResult = BlockingTaskFixer.ApplyToFile(group.Key, fileSites, supportsWaitAsync.Value);
                        progress?.Invoke(new(DiagnosticStage.ApplyNativeXunit1031,
                            DiagnosticProgressState.Finished, elapsed.Elapsed, 0, Path.GetFileName(group.Key)));
                    }
                    catch
                    {
                        progress?.Invoke(new(DiagnosticStage.ApplyNativeXunit1031,
                            DiagnosticProgressState.Finished, elapsed.Elapsed, -1, Path.GetFileName(group.Key)));
                        throw;
                    }
                    fixedCount += fileResult.FixedCount;
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(sarifPath))
                    {
                        File.Delete(sarifPath);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Best-effort temp-file cleanup.
                }
            }
        }

        int skipped = warnings.Length - fixedCount;
        if (fixedCount == 0)
        {
            return (build, $"xUnit1031: 0 fixed, {skipped} left unchanged (unsupported or no exact location).", 0, skipped);
        }

        SdkResult rebuilt = await ExecuteStepAsync(DiagnosticStage.VerifyNativeFixes,
            SdkDiagnostics.BuildArguments(path), cancellationToken, progress);
        string remaining = skipped > 0 ? $", {skipped} left unchanged" : string.Empty;
        return (rebuilt, $"xUnit1031: {fixedCount} fixed{remaining}. Review diff; run tests.", fixedCount, skipped);
    }

    private static bool SupportsWaitAsync(SdkResult result)
    {
        if (result.ExitCode != 0)
        {
            return false;
        }

        string[] lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length != 1)
        {
            return false;
        }

        Match match = NetWaitAsyncFramework.Match(lines[0]);
        return match.Success && int.TryParse(match.Groups["major"].Value, out int major) && major >= 6;
    }

    private static string? ResolveSourcePath(string sourceFile, string baseDirectory)
    {
        try
        {
            return Path.GetFullPath(Path.IsPathRooted(sourceFile)
                ? sourceFile : Path.Combine(baseDirectory, sourceFile));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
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
        string workspace = Directory.Exists(path) ? Path.GetFullPath(path)
            : Path.GetDirectoryName(Path.GetFullPath(path)) ?? Directory.GetCurrentDirectory();
        string[] locatedFiles = [.. LocatedTestCancellationTokenFiles(after.Output)
            .Select(file => ResolveSourcePath(file, workspace))
            .OfType<string>()
            .Where(file => TestCancellationTokenFixer.IsIncluded(file, includes, workspace))];
        if (locatedFiles.Length == 0)
        {
            return (after, null, 0);
        }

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
                await ApplyNativeTestCancellationTokenFixesAsync(projectFile, includes, workspace, cancellationToken, progress);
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
        string projectFile, string[] includes, string workspace, CancellationToken cancellationToken, Action<DiagnosticProgress>? progress)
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
                    site => ResolveSourcePath(site.FilePath, projectDirectory),
                    StringComparer.OrdinalIgnoreCase))
                {
                    if (sitesForFile.Key is null || !TestCancellationTokenFixer.IsIncluded(sitesForFile.Key, includes, workspace))
                    {
                        continue;
                    }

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
                {
                    File.Delete(sarifPath);
                }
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
            {
                files.Add(file);
            }
        }

        return [.. files.Distinct(StringComparer.OrdinalIgnoreCase)];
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
            {
                return projects.OrderBy(project => project, StringComparer.Ordinal).First();
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }

    private static DiagnosticRunResult Result(SdkResult build, Core.DiagnosticOptions options, IEnumerable<string>? onlyRuleIds = null)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(build.Output, options, onlyRuleIds);
        int exitCode = build.ExitCode != 0 ? 2 : findings.Count == 0 ? 0 : 1;
        return new(exitCode, build.Output, findings);
    }
}
