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
        string? configPath = FindConfigFile(currentDir);

        if (configPath is null)
        {
            CliOutput.Error("Error: Configuration file '.styly.toml' not found.");
            return 1;
        }

        StylyConfig config = LoadConfig(configPath);
        string baseDir = Path.GetDirectoryName(configPath)!;

        if (!FindAllMatchingFiles(config, baseDir, out List<string> filePaths))
        {
            return 0;
        }

        AnsiConsole.MarkupLine($"Found [bold]{filePaths.Count}[/] files. Loading semantic context...");
        try
        {
            if (settings.Project is not null)
            {
                using var projectContext = await ProjectSemanticContext.LoadAsync(settings.Project, filePaths, cancellationToken);
                return await ProcessAllAsync(config, filePaths, projectContext.Project, baseDir, settings.Verbose, settings.Check, cancellationToken, projectContext.Documents);
            }

            using AdhocWorkspace workspace = CreateSemanticWorkspace();
            Project project = workspace.CurrentSolution.GetProject(workspace.CurrentSolution.ProjectIds[0])!;
            return await ProcessAllAsync(config, filePaths, project, baseDir, settings.Verbose, settings.Check, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"Could not load formatting context: {ex.Message}");
            return 1;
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

        config.Exclude.ForEach(p => matcher.AddExclude(p));

        filePaths = [.. matcher.GetResultsInFullPath(baseDir)];

        if (filePaths.Count == 0)
        {
            CliOutput.Warning("No files matched the inclusion patterns.");
            return false;
        }

        return true;
    }

    private static async Task<int> ProcessAllAsync(StylyConfig config, List<string> filePaths, Project project, string configDirectory, bool verbose, bool check, CancellationToken cancellationToken, Dictionary<DocumentId, string>? loadedDocuments = null)
    {
        Dictionary<DocumentId, string> documentIds = loadedDocuments ?? [];

        if (loadedDocuments is null)
        {
            foreach (string path in filePaths)
            {
                var (content, encoding) = await SourceFile.ReadAsync(path, cancellationToken);
                SourceText sourceText = SourceText.From(content, encoding);
                Document document = project.AddDocument(Path.GetFileName(path), sourceText, filePath: path);
                project = document.Project;
                documentIds.Add(document.Id, path);
            }
        }

        int failedCount = 0;
        int changedCount = 0;
        int unchangedCount = 0;
        int namingCount = 0;
        int nativeCount = 0;
        CheckSeverity formattingSeverity = config.Checks.Categories.Apply(config.Checks.Formatting, CheckCategory.Style);

        async Task FormatFilesAsync()
        {
            foreach (KeyValuePair<DocumentId, string> entry in documentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Document doc = project.GetDocument(entry.Key)!;
                (FormatResult result, int namingFindings, int nativeFindings) = await ProcessDocument(doc, config.Format, config.Naming, config.Checks, entry.Value, configDirectory, verbose, check, loadedDocuments is not null, cancellationToken);
                namingCount += namingFindings;
                nativeCount += nativeFindings;
                switch (result)
                {
                    case FormatResult.Changed: changedCount++; break;
                    case FormatResult.Unchanged: unchangedCount++; break;
                    case FormatResult.Failed: failedCount++; break;
                }

                project = doc.Project.Solution.GetProject(project.Id)!;
            }
        }

        // Keep redirected/verbose output stable and avoid mixing individual file lines
        // with the live status renderer. Spectre handles non-interactive terminals too.
        if (verbose || Console.IsOutputRedirected || Console.IsErrorRedirected)
        {
            AnsiConsole.MarkupLine("Formatting files...");
            await FormatFilesAsync();
        }
        else
        {
            await AnsiConsole.Status().StartAsync("Formatting files...", async _ => await FormatFilesAsync());
        }

        string changedLabel = check ? formattingSeverity == CheckSeverity.Off ? "formatting changes ignored" : "would change" : "changed";
        AnsiConsole.WriteLine($"Done. {filePaths.Count} files checked, {changedCount} {changedLabel}, {unchangedCount} unchanged, {failedCount} failed.");
        if (check && changedCount > 0 && formattingSeverity != CheckSeverity.Off)
            AnsiConsole.WriteLine($"Formatting severity: {formattingSeverity.ToString().ToLowerInvariant()}.");
        if (check && config.Naming.HasEnabledRules())
            AnsiConsole.WriteLine($"{namingCount} naming finding(s). Naming checks do not rename symbols.");
        if (check && config.Checks.HasNativeChecks())
            AnsiConsole.WriteLine($"{nativeCount} native check finding(s). These checks do not modify source.");
        if (failedCount > 0 && !verbose)
        {
            CliOutput.Error("Run styly --verbose for exception details.");
        }
        return failedCount > 0 || (check && (changedCount > 0 && formattingSeverity != CheckSeverity.Off || namingCount > 0 || nativeCount > 0)) ? 1 : 0;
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
            throw new InvalidOperationException("Could not configure semantic workspace references.");

        return workspace;
    }

    private enum FormatResult { Changed, Unchanged, Failed }

    private static async Task<(FormatResult Result, int NamingFindings, int NativeFindings)> ProcessDocument(Document document, FormatOptions options, NamingOptions naming, CheckOptions checks, string filePath, string configDirectory, bool verbose, bool check, bool projectContext, CancellationToken cancellationToken)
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
                IReadOnlyList<NamingFinding> findings = NamingChecks.Analyze(root, naming);
                foreach (NamingFinding finding in findings)
                {
                    CheckSeverity severity = checks.Categories.Apply((CheckSeverity)finding.Severity, CheckCategory.Naming);
                    if (severity == CheckSeverity.Off) continue;
                    namingCount++;
                    CliOutput.Error($"{filePath}({finding.Line},{finding.Column}): {severity.ToString().ToLowerInvariant()}: {finding.Message} ({finding.Name})");
                }
            }
            if (check && checks.HasNativeChecks())
            {
                SyntaxNode root = await document.GetSyntaxRootAsync() ?? throw new InvalidOperationException("Could not get syntax root.");
                SemanticModel model = await document.GetSemanticModelAsync() ?? throw new InvalidOperationException("Could not get semantic model.");
                IReadOnlyList<NativeFinding> findings = NativeChecks.Analyze(root, model, checks, filePath, configDirectory);
                nativeCount = findings.Count;
                foreach (NativeFinding finding in findings)
                    CliOutput.Error($"{filePath}({finding.Line},{finding.Column}): {finding.Severity.ToString().ToLowerInvariant()}: {finding.Message}");
            }
            Document formattedDoc = await CodeFormatter.ReformatAsync(document, options);
            string newText = (await formattedDoc.GetTextAsync()).ToString();

            if (originalText != newText)
            {
                if (projectContext)
                {
                    string? error = await CompilerSafety.FindNewErrorAsync(document, newText, cancellationToken);
                    if (error is not null)
                        throw new InvalidOperationException($"Formatting introduced a compiler error: {error}");
                }
                if (!check)
                {
                    var (_, encoding) = await SourceFile.ReadAsync(filePath, cancellationToken);
                    await File.WriteAllTextAsync(filePath, newText, encoding, cancellationToken);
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"  Failed:    {fileName} ({ex.Message})");
            if (verbose)
            {
                CliOutput.Error($"  Exception details for {filePath}:{Environment.NewLine}{ex}");
            }
            return (FormatResult.Failed, namingCount, nativeCount);
        }
    }

    private static StylyConfig LoadConfig(string path)
    {
        string toml = File.ReadAllText(path);
        return ConfigurationToml.Deserialize(toml);
    }

    internal static string? FindConfigFile(string dir)
    {
        DirectoryInfo? current = new(dir);

        while (current is not null)
        {
            string path = Path.Combine(current.FullName, ".styly.toml");

            if (File.Exists(path))
            {
                return path;
            }

            current = current.Parent;
        }

        return null;
    }
}
