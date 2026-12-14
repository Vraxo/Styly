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
            AnsiConsole.WriteLine("Building with SDK analyzers (restore/build may access configured package feeds)...");
            if (fix)
            {
                AnsiConsole.WriteLine($"Applying code fixes for {string.Join(", ", SupportedDiagnostics.EnabledFixes(options))} only, each when the project's analyzers provide one. Review the resulting diff, including reflection/proxy assumptions.");
                AnsiConsole.WriteLine("Nullable contracts, culture choices, exception semantics, hidden members, and publish settings are not guessed.");
            }

            DiagnosticOperation operation = new(SdkDiagnostics.RunAsync);
            DiagnosticRunResult result = await operation.RunAsync(path, fix, cancellationToken, options);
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
