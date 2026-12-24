using Spectre.Console;
using Styly.Diagnostics;
using Styly.Core;

namespace Styly.Cli;

internal static class DiagnosticCommandRunner
{
    public static async Task<int> RunAsync(DiagnosticSettings settings, bool fix, CancellationToken cancellationToken)
    {
        try
        {
            string target = Path.GetFullPath(settings.Log ?? settings.Path);
            string directory = Directory.Exists(target) ? target : Path.GetDirectoryName(target)!;
            string? configPath = ProjectFormatCommand.FindConfigFile(directory);
            DiagnosticOptions options = configPath is null ? new() : ConfigurationToml.Deserialize(File.ReadAllText(configPath)).Diagnostics;
            SupportedDiagnostics.ValidateOptions(options);
            string[] onlyValues = SplitValues(settings.Only);
            string[] includeValues = SplitValues(settings.Include);
            if (!fix && (onlyValues.Length > 0 || includeValues.Length > 0))
            {
                CliOutput.Error("--only and --include are only supported with 'styly fix' (without --log), so a single rule/file can be trialled in isolation.");
                return 2;
            }

            if (settings.Log is not null)
            {
                if (fix)
                {
                    CliOutput.Error("--log is read-only; use styly check --log, or styly fix with a project/solution.");
                    return 2;
                }

                return Report(await File.ReadAllTextAsync(settings.Log, cancellationToken), options);
            }

            string path = Path.GetFullPath(settings.Path);
            // Resolve/validate `--only` and `--include` before starting the SDK,
            // so a typo can never modify sources.
            IReadOnlyList<string> onlyIds = [];
            string[] includes = [];
            if (fix)
            {
                onlyIds = SupportedDiagnostics.NormalizeOnly(onlyValues);
                includes = ResolveIncludes(includeValues, path);
            }

            AnsiConsole.WriteLine("Building with SDK analyzers (restore/build may access configured package feeds)...");
            if (fix)
            {
                IReadOnlyList<string> fixIds = SupportedDiagnostics.EnabledFixes(options, onlyIds);
                AnsiConsole.WriteLine($"Applying code fixes for {string.Join(", ", fixIds)} only, each when the project's analyzers provide one. Review the resulting diff, including reflection/proxy assumptions.");
                if (onlyIds.Count > 0)
                    AnsiConsole.WriteLine(fixIds.Count > 0
                        ? $"--only trial: limiting this run to {string.Join(", ", onlyIds)} using their .styly.toml preferences; fixing {string.Join(", ", fixIds)} and ignoring all other rules. The config file is not edited."
                        : $"--only trial: limiting this run to {string.Join(", ", onlyIds)}, but none of them is set to \"fix\" in .styly.toml, so nothing will be fixed; set the rule to \"fix\" in .styly.toml to trial its code fix.");
                if (includes.Length > 0)
                    AnsiConsole.WriteLine($"Limiting fixes to: {string.Join(", ", includes)}");
                AnsiConsole.WriteLine("Nullable contracts, culture choices, exception semantics, hidden members, and publish settings are not guessed.");
            }

            DiagnosticOperation operation = new(SdkDiagnostics.RunAsync);
            DiagnosticRunResult result = await operation.RunAsync(path, fix, cancellationToken, options, onlyIds, includes);
            AnsiConsole.WriteLine(result.Output);
            ReportFindings(result.Findings);
            return result.ExitCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"Diagnostic operation failed: {ex.Message}");
            return 2;
        }
    }

    private static string[] SplitValues(string[]? values) =>
        values is null
            ? []
            : values.SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToArray();

    // `dotnet format --include` wants paths relative to the workspace. Accept
    // a path relative to the current directory or to the project/solution
    // directory, and an absolute path inside that directory, and relativize it.
    // Globs are passed through untouched; plain paths must exist, so a typo
    // fails loudly instead of silently fixing nothing.
    private static string[] ResolveIncludes(string[] values, string targetPath)
    {
        if (values.Length == 0)
            return [];

        string workspaceDir = Directory.Exists(targetPath) ? targetPath : Path.GetDirectoryName(targetPath)!;
        List<string> resolved = [];
        foreach (string raw in values)
        {
            if (raw.Contains('*') || raw.Contains('?') || raw.Contains('['))
            {
                resolved.Add(raw);
                continue;
            }

            string[] candidates = Path.IsPathFullyQualified(raw)
                ? [raw]
                : [Path.GetFullPath(raw), Path.GetFullPath(Path.Combine(workspaceDir, raw))];
            string? existing = candidates.FirstOrDefault(c => File.Exists(c) || Directory.Exists(c));
            if (existing is null)
                throw new InvalidDataException($"--include path '{raw}' does not exist (relative to the current directory or the project/solution directory).");

            string relative = Path.GetRelativePath(workspaceDir, existing);
            bool outsideWorkspace = relative == ".."
                || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal);
            // `dotnet format --include` treats folder paths specially when they
            // end in a directory separator; GetRelativePath strips it.
            if (!outsideWorkspace && relative != "." && Directory.Exists(existing)
                && (raw.EndsWith(Path.DirectorySeparatorChar) || raw.EndsWith(Path.AltDirectorySeparatorChar)))
            {
                relative += Path.DirectorySeparatorChar;
            }

            resolved.Add(outsideWorkspace ? existing : relative);
        }

        return resolved.Distinct(StringComparer.Ordinal).ToArray();
    }

    private static int Report(string log, DiagnosticOptions options)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(log, options);
        ReportFindings(findings);
        return findings.Count == 0 ? 0 : 1;
    }

    private static void ReportFindings(IReadOnlyList<DiagnosticFinding> findings)
    {
        foreach (DiagnosticFinding finding in findings)
        {
            AnsiConsole.WriteLine(finding.Message);
            AnsiConsole.WriteLine($"  Guidance: {SupportedDiagnostics.Rules[finding.Id].Guidance}");
        }

        AnsiConsole.WriteLine($"{findings.Count} supported diagnostic finding(s). Unsupported and disabled diagnostics are not counted.");
        AnsiConsole.WriteLine("Build checks do not run publish. Use 'styly check --log <publish.log>' to inspect NETSDK1236.");
    }
}
