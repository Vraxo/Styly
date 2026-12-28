using System.Globalization;
using System.Text.RegularExpressions;
using Styly.Diagnostics;

namespace Styly.Cli;

/// <summary>Concise, live CLI presentation; the operation retains the full SDK log for --verbose.</summary>
internal sealed class DiagnosticCommandOutput(TextWriter writer)
{
    private const int MaxDisplayedFindings = 20;
    private const int MaxDisplayedErrors = 10;

    private static readonly Regex LocationPattern = new(
        @"^(?<file>.+)\((?<line>\d+),(?<column>\d+)\):\s*(?:warning|error)\s+[A-Za-z]+\d+\s*:\s*(?<message>.*)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex ErrorPattern = new(
        @"(?:\berror\s+[A-Za-z]+\d+\s*:|^\s*error\s*:|\bexception\s*:|\bfailed\s+to\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    internal static string StageLabel(DiagnosticProgress update)
    {
        return update.Stage switch
        {
            DiagnosticStage.Build => "Building",
            DiagnosticStage.ApplySdkFixes => $"Applying SDK fixes ({update.Detail})",
            DiagnosticStage.Verify => "Verifying",
            DiagnosticStage.LocateXunit1051 => $"Locating xUnit1051 sites ({update.Detail})",
            DiagnosticStage.LocateXunit1031 => $"Locating xUnit1031 sites ({update.Detail})",
            DiagnosticStage.InspectTargetFramework => "Checking target framework",
            DiagnosticStage.ApplyNativeXunit1031 => "Fixing xUnit1031 sites",
            DiagnosticStage.VerifyNativeFixes => "Verifying native fixes",
            _ => "Working"
        };
    }

    internal static string CompletedStageLabel(DiagnosticProgress update)
    {
        string label = update.Stage switch
        {
            DiagnosticStage.Build => "Build",
            DiagnosticStage.ApplySdkFixes => $"SDK fixes ({update.Detail})",
            DiagnosticStage.Verify => "Verification",
            DiagnosticStage.LocateXunit1051 => $"xUnit1051 scan ({update.Detail})",
            DiagnosticStage.LocateXunit1031 => $"xUnit1031 scan ({update.Detail})",
            DiagnosticStage.InspectTargetFramework => "Target framework check",
            DiagnosticStage.ApplyNativeXunit1031 => "xUnit1031 fixes",
            DiagnosticStage.VerifyNativeFixes => "Native fix verification",
            _ => "Work"
        };
        string elapsed = update.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
        return update.ExitCode switch
        {
            0 => $"{label} ({elapsed}s)",
            -1 or null => $"{label}: stopped ({elapsed}s)",
            _ => $"{label}: exit {update.ExitCode} ({elapsed}s)"
        };
    }

    // Used only when stdout/stderr is redirected: no cursor movement or ANSI
    // animation should leak into a log file. Interactive runs use a spinner.
    public void Progress(DiagnosticProgress update)
    {
        string label = StageLabel(update);
        switch (update.State)
        {
            case DiagnosticProgressState.Started:
                Line($"{label}...");
                break;
            case DiagnosticProgressState.Finished:
                string elapsed = update.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
                Line(update.ExitCode == 0
                    ? $"{label}: done ({elapsed}s)."
                    : $"{label}: exited {update.ExitCode} ({elapsed}s).");
                break;
            default:
                break;
        }
    }

    public void Scope(IReadOnlyList<string> only, IReadOnlyList<string> fixIds, IReadOnlyList<string> includes)
    {
        if (fixIds.Count == 0)
        {
            Line(only.Count == 0
                ? "No fixes enabled; source files will not change."
                : $"No fixes enabled for {string.Join(", ", only)}; source files will not change.");
        }

        if (includes.Count > 0 && fixIds.Count > 0)
        {
            Line($"Files: {string.Join(", ", includes)}");
        }
    }

    public void Result(DiagnosticRunResult result, string workspaceDirectory, bool verbose, bool fix, IReadOnlyList<string> only)
    {
        // On full success, the final build already verified the fallback's
        // changes. Say so once instead of printing a fix note plus "no findings".
        // Keep the detailed note for --verbose, partial fixes, and failures.
        if (!verbose && fix && result.ExitCode == 0 && result.Findings.Count == 0
            && (result.NativeXunit1051FixedCount > 0 || result.NativeXunit1031FixedCount > 0))
        {
            if (result.NativeXunit1051FixedCount > 0)
            {
                Line($"xUnit1051: {result.NativeXunit1051FixedCount} fixed, 0 remaining.");
            }

            if (result.NativeXunit1031FixedCount > 0)
            {
                Line($"xUnit1031: {result.NativeXunit1031FixedCount} fixed, 0 remaining. Review diff; run tests.");
            }

            return;
        }

        if (verbose)
        {
            if (!string.IsNullOrWhiteSpace(result.Output))
            {
                Line(result.Output.TrimEnd());
            }
        }
        else
        {
            if (result.ExitCode == 2)
            {
                FailureDetails(result.Output, result.Note);
            }

            if (!string.IsNullOrWhiteSpace(result.Note))
            {
                Line(result.Note);
            }
            else if (result.ExitCode == 2)
            {
                Line(fix ? "Build failed; no fixes were applied." : "Build failed.");
            }
        }

        if (result.ExitCode != 2 || result.Findings.Count > 0)
        {
            Findings(result.Findings, workspaceDirectory, verbose, only, afterFix: fix);
        }
    }

    public void Findings(IReadOnlyList<DiagnosticFinding> findings, string workspaceDirectory, bool verbose,
        IReadOnlyList<string> only, bool afterFix = false)
    {
        if (findings.Count == 0)
        {
            string scope = only.Count == 0 ? "supported" : string.Join(", ", only);
            Line(afterFix
                ? $"Final build: no {scope} findings remain."
                : $"No {scope} findings.");
            return;
        }

        int displayed = 0;
        foreach (IGrouping<string, DiagnosticFinding> group in findings.GroupBy(f => f.Id))
        {
            DiagnosticFinding[] groupFindings = [.. group];
            Line($"{group.Key}: {groupFindings.Length} finding(s).");
            if (!verbose)
            {
                int count = Math.Min(MaxDisplayedFindings - displayed, groupFindings.Length);
                foreach (DiagnosticFinding finding in groupFindings.Take(count))
                {
                    Line($"  {LocationOrMessage(finding, workspaceDirectory)}");
                }

                displayed += count;
                if (groupFindings.Length > count)
                {
                    Line($"  ... {groupFindings.Length - count} more; use --verbose for the full SDK log.");
                }
            }

            Line($"  Tip: {SupportedDiagnostics.Rules[group.Key].Guidance}");
        }
    }

    private void FailureDetails(string output, string? note)
    {
        string[] noteLines = note?.Split('\n').Select(line => line.TrimEnd('\r')).ToArray() ?? [];
        string[] lines = [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r'))
            .Where(line => !string.IsNullOrWhiteSpace(line) && !noteLines.Contains(line))];
        string[] errors = [.. lines.Where(line => ErrorPattern.IsMatch(line)).Distinct(StringComparer.Ordinal)];
        // Some SDK failures do not include an `error CODE:` line (e.g. a
        // crashed formatter). Keep a small tail in that case, not every build warning.
        string[] details = errors.Length > 0
            ? errors
            : [.. lines.Where(line => !line.Contains(": warning ", StringComparison.OrdinalIgnoreCase))
                .TakeLast(MaxDisplayedErrors).Distinct(StringComparer.Ordinal)];
        foreach (string line in details.Take(MaxDisplayedErrors))
        {
            Line(line);
        }

        if (details.Length > MaxDisplayedErrors)
        {
            Line($"... {details.Length - MaxDisplayedErrors} more errors; use --verbose for the full SDK log.");
        }
        else
        {
            Line("Use --verbose for the full SDK log.");
        }
    }

    private static string LocationOrMessage(DiagnosticFinding finding, string workspaceDirectory)
    {
        Match match = LocationPattern.Match(finding.Message);
        if (!match.Success)
        {
            return finding.Message;
        }

        string file = match.Groups["file"].Value;
        try
        {
            if (Path.IsPathFullyQualified(file))
            {
                string relative = Path.GetRelativePath(workspaceDirectory, file);
                if (relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                {
                    file = relative;
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // Keep the SDK's original path if it cannot be relativized.
        }

        string location = $"{file}:{match.Groups["line"].Value}:{match.Groups["column"].Value}";
        // xUnit1051 repeats the same advice at every site; other diagnostics
        // often name the specific argument or type in their message.
        if (finding.Id.Equals("xUnit1051", StringComparison.OrdinalIgnoreCase))
        {
            return location;
        }

        string message = match.Groups["message"].Value;
        if (message.Length > 140)
        {
            message = message[..137] + "...";
        }

        return $"{location} — {message}";
    }

    private void Line(string text)
    {
        writer.WriteLine(text);
        writer.Flush(); // Show each stage even when the SDK is silent.
    }
}
