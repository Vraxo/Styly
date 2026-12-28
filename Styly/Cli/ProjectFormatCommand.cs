using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.FileSystemGlobbing;
using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Core;
using Styly.Checks;
using Styly.Naming;

namespace Styly.Cli;

/// <summary>
/// Formats the C# files matched by the nearest .styly.toml file.
/// </summary>
public sealed class ProjectFormatCommand : AsyncCommand<ProjectFormatSettings>
{
    /// <inheritdoc />
    public override async Task<int> ExecuteAsync(CommandContext context, ProjectFormatSettings settings, CancellationToken cancellationToken)
    {
        string currentDir = Directory.GetCurrentDirectory();
        // A configuration file is optional: every setting has a built-in default.
        // Without one, the current folder is the base and the defaults apply.
        string? configPath = FindConfigFile(currentDir);
        StylyConfig config = configPath is null ? new StylyConfig() : LoadConfig(configPath);
        string baseDir = configPath is null ? currentDir : Path.GetDirectoryName(configPath)!;

        bool interactive = !settings.Verbose && !Console.IsOutputRedirected && !Console.IsErrorRedirected
            && AnsiConsole.Console.Profile.Capabilities.Interactive && AnsiConsole.Console.Profile.Capabilities.Ansi;

        List<string> filePaths = [];
        // Globbing a large tree can take a while; show the same spinner as the loading step.
        bool foundFiles = interactive
            ? AnsiConsole.Status().Spinner(Spinner.Known.Dots).Start("Finding files...",
                _ => FindAllMatchingFiles(config, baseDir, out filePaths))
            : FindAllMatchingFiles(config, baseDir, out filePaths);
        if (!foundFiles)
        {
            return 0;
        }

        AnsiConsole.MarkupLine($"Found [bold]{filePaths.Count}[/] files.");

        var loaded = interactive
            ? await AnsiConsole.Status().Spinner(Spinner.Known.Dots).StartAsync("Loading semantic context...",
                _ => LoadSemanticContextAsync(filePaths, cancellationToken))
            : await LoadWithPlainStatusAsync(filePaths, cancellationToken);
        using (loaded.Workspace)
        {
            return await ProcessAllAsync(config, loaded.Documents, loaded.Project, baseDir,
                settings.Verbose, settings.Check, interactive, cancellationToken);
        }
    }

    private static bool FindAllMatchingFiles(StylyConfig config, string baseDir, out List<string> filePaths)
    {
        Matcher matcher = new();

        if (config.Include.Count == 0)
        {
            _ = matcher.AddInclude("**/*.cs");
        }
        else
        {
            config.Include.ForEach(p => matcher.AddInclude(p));
        }

        // Build output holds generated sources; never format it, whether or not a config excludes it.
        _ = matcher.AddExclude("**/bin/**");
        _ = matcher.AddExclude("**/obj/**");
        config.Exclude.ForEach(p => matcher.AddExclude(p));

        filePaths = [.. matcher.GetResultsInFullPath(baseDir)];

        if (filePaths.Count == 0)
        {
            CliOutput.Warning("No files matched the inclusion patterns.");
            return false;
        }

        return true;
    }

    private static async Task<(AdhocWorkspace Workspace, Project Project, Dictionary<DocumentId, string> Documents)>
        LoadWithPlainStatusAsync(List<string> filePaths, CancellationToken cancellationToken)
    {
        AnsiConsole.WriteLine("Loading semantic context...");
        return await LoadSemanticContextAsync(filePaths, cancellationToken);
    }

    private static async Task<(AdhocWorkspace Workspace, Project Project, Dictionary<DocumentId, string> Documents)>
        LoadSemanticContextAsync(List<string> filePaths, CancellationToken cancellationToken)
    {
        AdhocWorkspace workspace = CreateSemanticWorkspace();
        try
        {
            Project project = workspace.CurrentSolution.GetProject(workspace.CurrentSolution.ProjectIds[0])!;
            Dictionary<DocumentId, string> documentIds = [];
            foreach (string path in filePaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SourceText sourceText = SourceText.From(await File.ReadAllTextAsync(path, cancellationToken));
                Document document = project.AddDocument(Path.GetFileName(path), sourceText, filePath: path);
                project = document.Project;
                documentIds.Add(document.Id, path);
            }
            return (workspace, project, documentIds);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    private static async Task<int> ProcessAllAsync(StylyConfig config, Dictionary<DocumentId, string> documentIds,
        Project project, string configDirectory, bool verbose, bool check, bool interactive, CancellationToken cancellationToken)
    {
        int totalFiles = documentIds.Count;
        int completedFiles = 0;
        int failedCount = 0;
        int changedCount = 0;
        int unchangedCount = 0;
        int namingCount = 0;
        int nativeCount = 0;
        List<string> pendingErrors = [];
        Action<string> reportError = interactive ? pendingErrors.Add : CliOutput.Error;
        CheckSeverity formattingSeverity = config.Checks.Categories.Apply(config.Checks.Formatting, CheckCategory.Style);

        async Task FormatFilesAsync(Action<int>? reportCompleted)
        {
            foreach (KeyValuePair<DocumentId, string> entry in documentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Document doc = project.GetDocument(entry.Key)!;
                (FormatResult result, int namingFindings, int nativeFindings) = await ProcessDocument(doc, config.Format, config.Naming, config.Checks,
                    entry.Value, configDirectory, verbose, check, reportError);
                namingCount += namingFindings;
                nativeCount += nativeFindings;
                switch (result)
                {
                    case FormatResult.Changed: changedCount++; break;
                    case FormatResult.Unchanged: unchangedCount++; break;
                    case FormatResult.Failed: failedCount++; break;
                    default:
                        break;
                }

                project = doc.Project.Solution.GetProject(project.Id)!;
                completedFiles++;
                reportCompleted?.Invoke(completedFiles);
            }
        }

        if (verbose)
        {
            // Per-file lines already give live progress; don't duplicate them.
            AnsiConsole.WriteLine(check ? "Checking files..." : "Formatting files...");
            await FormatFilesAsync(null);
        }
        else if (interactive)
        {
            await RunWithProgressAsync(AnsiConsole.Console, totalFiles, check, FormatFilesAsync);
        }
        else
        {
            await RunWithPlainProgressAsync(AnsiConsole.Console, totalFiles, check, FormatFilesAsync);
        }

        foreach (string error in pendingErrors)
        {
            CliOutput.Error(error);
        }

        string changedLabel = check ? formattingSeverity == CheckSeverity.Off ? "formatting changes ignored" : "would change" : "changed";
        AnsiConsole.WriteLine($"Done. {totalFiles} files checked, {changedCount} {changedLabel}, {unchangedCount} unchanged, {failedCount} failed.");
        if (check && changedCount > 0 && formattingSeverity != CheckSeverity.Off)
        {
            AnsiConsole.WriteLine($"Formatting severity: {formattingSeverity.ToString().ToLowerInvariant()}.");
        }

        if (check && config.Naming.HasEnabledRules())
        {
            AnsiConsole.WriteLine($"{namingCount} naming finding(s). Naming checks do not rename symbols.");
        }

        if (check && config.Checks.HasNativeChecks())
        {
            AnsiConsole.WriteLine($"{nativeCount} native check finding(s). These checks do not modify source.");
        }

        if (failedCount > 0 && !verbose)
        {
            CliOutput.Error("Run styly format --verbose for exception details.");
        }
        return failedCount > 0 || (check && ((changedCount > 0 && formattingSeverity != CheckSeverity.Off) || namingCount > 0 || nativeCount > 0)) ? 1 : 0;
    }

    internal static Task RunWithProgressAsync(IAnsiConsole console, int totalFiles, bool check,
        Func<Action<int>, Task> format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalFiles);
        Progress progress = new(console) { AutoClear = true, AutoRefresh = false, ExcludeVerticalPadding = true };
        progress.Columns(new TaskDescriptionColumn { Alignment = Justify.Left },
            new ProgressBarColumn { Width = 20 });
        return progress.StartAsync(async context =>
        {
            ProgressTask task = context.AddTask(FileProgressLabel(0, totalFiles, check), maxValue: totalFiles);
            context.Refresh(); // Show 0/N immediately, even if the first file is slow.
            await format(completed =>
            {
                task.Value = completed;
                task.Description = FileProgressLabel(completed, totalFiles, check);
                context.Refresh();
            });
        });
    }

    internal static Task RunWithPlainProgressAsync(IAnsiConsole console, int totalFiles, bool check,
        Func<Action<int>, Task> format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalFiles);
        void Line(int completed)
        {
            console.WriteLine(FileProgressLabel(completed, totalFiles, check));
            console.Profile.Out.Writer.Flush();
        }

        Line(0);
        int lastTenth = 0;
        return format(completed =>
        {
            int tenth = (int)((long)completed * 10 / totalFiles);
            if (completed != 1 && completed != totalFiles && tenth <= lastTenth)
            {
                return;
            }

            lastTenth = tenth;
            Line(completed);
        });
    }

    private static string FileProgressLabel(int completed, int total, bool check)
    {
        return $"{(check ? "Checking" : "Formatting")} {completed}/{total} {(total == 1 ? "file" : "files")}";
    }

    private static AdhocWorkspace CreateSemanticWorkspace()
    {
        AdhocWorkspace workspace = new();
        IEnumerable<PortableExecutableReference> references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator)
            .Where(path => !string.IsNullOrEmpty(path) && File.Exists(path))
            .Select(path => MetadataReference.CreateFromFile(path));

        Project project = workspace.AddProject("StylyContext", LanguageNames.CSharp).WithMetadataReferences(references);
        if (!workspace.TryApplyChanges(project.Solution))
        {
            throw new InvalidOperationException("Could not configure semantic workspace references.");
        }

        return workspace;
    }

    private enum FormatResult { Changed, Unchanged, Failed }

    private static async Task<(FormatResult Result, int NamingFindings, int NativeFindings)> ProcessDocument(Document document,
        FormatOptions options, NamingOptions naming, CheckOptions checks, string filePath, string configDirectory,
        bool verbose, bool check, Action<string> reportError)
    {
        string fileName = Path.GetFileName(filePath);
        int namingCount = 0;
        int nativeCount = 0;

        try
        {
            string originalText = (await document.GetTextAsync()).ToString();
            if (check && naming.HasEnabledRules())
            {
                SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException("Could not get syntax root.");
                SemanticModel? semanticModel = null;
                if (naming.TestMethods.Severity != NamingSeverity.Off)
                {
                    semanticModel = await document.GetSemanticModelAsync() ??
                        throw new InvalidOperationException("Could not get semantic model.");
                }
                IReadOnlyList<NamingFinding> findings = NamingChecks.Analyze(root, naming, semanticModel);
                foreach (NamingFinding finding in findings)
                {
                    CheckSeverity severity = checks.Categories.Apply((CheckSeverity)finding.Severity, CheckCategory.Naming);
                    if (severity == CheckSeverity.Off)
                    {
                        continue;
                    }

                    namingCount++;
                    reportError($"{filePath}({finding.Line},{finding.Column}): {severity.ToString().ToLowerInvariant()}: {finding.Message} ({finding.Name})");
                }
            }
            if (check && checks.HasNativeChecks())
            {
                SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException("Could not get syntax root.");
                SemanticModel model = await document.GetSemanticModelAsync() ?? throw new InvalidOperationException("Could not get semantic model.");
                IReadOnlyList<NativeFinding> findings = NativeChecks.Analyze(root, model, checks, filePath, configDirectory);
                nativeCount = findings.Count;
                foreach (NativeFinding finding in findings)
                {
                    reportError($"{filePath}({finding.Line},{finding.Column}): {finding.Severity.ToString().ToLowerInvariant()}: {finding.Message}");
                }
            }
            Document formattedDoc = await CodeFormatter.ReformatAsync(document, options);
            string newText = (await formattedDoc.GetTextAsync()).ToString();

            if (originalText != newText)
            {
                if (!check)
                {
                    await File.WriteAllTextAsync(filePath, newText);
                }
                if (verbose)
                {
                    string label = check ? "Would format" : "Formatted";
                    AnsiConsole.MarkupLine($"  [green]{label}:[/] {Markup.Escape(fileName)}");
                }
                return (FormatResult.Changed, namingCount, nativeCount);
            }
            if (verbose)
            {
                AnsiConsole.MarkupLine($"  [dim]Unchanged:[/] {Markup.Escape(fileName)}");
            }

            return (FormatResult.Unchanged, namingCount, nativeCount);
        }
        catch (Exception ex)
        {
            reportError($"  Failed:    {fileName} ({ex.Message})");
            if (verbose)
            {
                reportError($"  Exception details for {filePath}:{Environment.NewLine}{ex}");
            }
            return (FormatResult.Failed, namingCount, nativeCount);
        }
    }

    internal static StylyConfig LoadConfig(string path)
    {
        return ConfigurationToml.LoadFile(path);
    }

    /// <summary>Finds the nearest .styly.toml or .styly.json. Both in one folder is an error, because the choice would be ambiguous.</summary>
    internal static string? FindConfigFile(string dir)
    {
        DirectoryInfo? current = new(dir);

        while (current is not null)
        {
            string toml = Path.Combine(current.FullName, ".styly.toml");
            string json = Path.Combine(current.FullName, ".styly.json");
            bool hasToml = File.Exists(toml);
            bool hasJson = File.Exists(json);

            if (hasToml && hasJson)
            {
                throw new InvalidDataException(
                    $"Both .styly.toml and .styly.json exist in '{current.FullName}'. Keep only one.");
            }

            if (hasToml)
            {
                return toml;
            }

            if (hasJson)
            {
                return json;
            }

            current = current.Parent;
        }

        return null;
    }
}
