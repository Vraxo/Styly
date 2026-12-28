using Spectre.Console;
using Spectre.Console.Rendering;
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
            DiagnosticOptions options = configPath is null ? new() : ProjectFormatCommand.LoadConfig(configPath).Diagnostics;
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

                return Report(await File.ReadAllTextAsync(settings.Log, cancellationToken), options,
                    directory, settings.Verbose);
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

            DiagnosticCommandOutput output = new(Console.Out);
            if (fix)
            {
                output.Scope(onlyIds, SupportedDiagnostics.EnabledFixes(options, onlyIds), includes);
            }

            DiagnosticOperation operation = new(SdkDiagnostics.RunAsync);
            Task<DiagnosticRunResult> RunOperationAsync(Action<DiagnosticProgress> progress)
            {
                return operation.RunAsync(path, fix, cancellationToken, options, onlyIds, includes, progress);
            }

            DiagnosticRunResult result;
            if (Console.IsOutputRedirected || Console.IsErrorRedirected)
            {
                // Plain, flushed stage lines for pipes/logs; never write spinner escape sequences there.
                result = await RunOperationAsync(output.Progress);
            }
            else
            {
                // The SDK's output is buffered, so the progress display owns the
                // terminal until the operation finishes (including on failure/cancel).
                result = await RunWithSpinnerAsync(AnsiConsole.Console, RunOperationAsync);
            }

            output.Result(result, directory, settings.Verbose, fix, onlyIds);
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

    internal static Task<DiagnosticRunResult> RunWithSpinnerAsync(
        IAnsiConsole console, Func<Action<DiagnosticProgress>, Task<DiagnosticRunResult>> run)
    {
        // A single Status task overwrites its previous label. Keep one row per
        // stage instead: only the active row spins, and completed rows stay
        // visible after the operation (without separate start/done lines).
        Progress display = new(console)
        {
            AutoClear = false,
            HideCompleted = false,
            ExcludeVerticalPadding = true
        };
        display.Columns(new DiagnosticStageColumn(), new TaskDescriptionColumn { Alignment = Justify.Left });
        return display.StartAsync(async context =>
        {
            ProgressTask? active = null;
            string? activeLabel = null;
            void StopUnfinished()
            {
                if (active is not { IsFinished: false })
                {
                    return;
                }

                active.Tag = -1;
                active.Description = Markup.Escape($"{activeLabel}: interrupted");
                active.StopTask();
                context.Refresh();
            }

            try
            {
                return await run(update =>
                {
                    if (update.State == DiagnosticProgressState.Started)
                    {
                        StopUnfinished();
                        activeLabel = DiagnosticCommandOutput.StageLabel(update);
                        // Task descriptions are Spectre markup; never interpret
                        // project filenames containing brackets as formatting.
                        active = context.AddTask(Markup.Escape(activeLabel + "..."));
                        active.IsIndeterminate = true;
                    }
                    else if (active is { IsFinished: false })
                    {
                        active.Tag = update.ExitCode ?? -1;
                        active.Description = Markup.Escape(DiagnosticCommandOutput.CompletedStageLabel(update));
                        active.StopTask();
                    }
                    context.Refresh();
                });
            }
            finally
            {
                // Exceptions outside an SDK step can leave an active stage.
                // Do not leave a spinning row behind when the command exits.
                StopUnfinished();
            }
        });
    }

    private sealed class DiagnosticStageColumn : ProgressColumn
    {
        private readonly SpinnerColumn _dots = new(Spinner.Known.Dots);

        public override IRenderable Render(RenderOptions options, ProgressTask task, TimeSpan deltaTime)
        {
            if (!task.IsFinished)
            {
                return _dots.Render(options, task, deltaTime);
            }

            bool succeeded = task.Tag is int exitCode && exitCode == 0;
            return new Markup(succeeded
                ? options.Unicode ? "[green]✓[/]" : "[green]+[/]"
                : options.Unicode ? "[red]×[/]" : "[red]x[/]");
        }

        public override int? GetColumnWidth(RenderOptions options)
        {
            return _dots.GetColumnWidth(options);
        }
    }

    private static string[] SplitValues(string[]? values)
    {
        return values is null
            ? []
            : [.. values.SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
    }

    // `dotnet format --include` wants paths relative to the workspace. Accept
    // a path relative to the current directory or to the project/solution
    // directory, and an absolute path inside that directory, and relativize it.
    // Globs are passed through untouched; plain paths must exist, so a typo
    // fails loudly instead of silently fixing nothing.
    private static string[] ResolveIncludes(string[] values, string targetPath)
    {
        if (values.Length == 0)
        {
            return [];
        }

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
            string? existing = candidates.FirstOrDefault(c => File.Exists(c) || Directory.Exists(c)) ?? throw new InvalidDataException($"--include path '{raw}' does not exist (relative to the current directory or the project/solution directory).");
            string relative = Path.GetRelativePath(workspaceDir, existing);
            bool outsideWorkspace = relative == ".."
                || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal);
            // Both the SDK and native fixers need to distinguish folders from
            // files. GetRelativePath strips the directory separator.
            bool directory = Directory.Exists(existing);
            if (!outsideWorkspace && relative != "." && directory)
            {
                relative += Path.DirectorySeparatorChar;
            }

            resolved.Add(outsideWorkspace && directory
                ? existing.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar
                : outsideWorkspace ? existing : relative);
        }

        return [.. resolved.Distinct(StringComparer.Ordinal)];
    }

    private static int Report(string log, DiagnosticOptions options, string directory, bool verbose)
    {
        IReadOnlyList<DiagnosticFinding> findings = SupportedDiagnostics.EnabledFindings(log, options);
        new DiagnosticCommandOutput(Console.Out).Result(
            new DiagnosticRunResult(findings.Count == 0 ? 0 : 1, log, findings),
            directory, verbose, fix: false, only: []);
        return findings.Count == 0 ? 0 : 1;
    }
}
