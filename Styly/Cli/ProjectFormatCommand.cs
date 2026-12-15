using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.FileSystemGlobbing;
using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Core;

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
        using AdhocWorkspace workspace = CreateSemanticWorkspace();
        Project project = workspace.CurrentSolution.GetProject(workspace.CurrentSolution.ProjectIds[0])!;

        int failedCount = await ProcessAllAsync(config, filePaths, project, settings.Verbose, cancellationToken);

        return failedCount == 0 ? 0 : 1;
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

    private static async Task<int> ProcessAllAsync(StylyConfig config, List<string> filePaths, Project project, bool verbose, CancellationToken cancellationToken)
    {
        Dictionary<DocumentId, string> documentIds = [];

        foreach (string path in filePaths)
        {
            SourceText sourceText = SourceText.From(await File.ReadAllTextAsync(path, cancellationToken));
            Document document = project.AddDocument(Path.GetFileName(path), sourceText, filePath: path);
            project = document.Project;

            documentIds.Add(document.Id, path);
        }

        int failedCount = 0;
        int changedCount = 0;
        int unchangedCount = 0;

        async Task FormatFilesAsync()
        {
            foreach (KeyValuePair<DocumentId, string> entry in documentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Document doc = project.GetDocument(entry.Key)!;
                FormatResult result = await ProcessDocument(doc, config.Format, entry.Value, verbose);
                switch (result)
                {
                    case FormatResult.Changed: changedCount++; break;
                    case FormatResult.Unchanged: unchangedCount++; break;
                    case FormatResult.Failed: failedCount++; break;
                    default:
                        break;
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

        AnsiConsole.WriteLine($"Done. {filePaths.Count} files checked, {changedCount} changed, {unchangedCount} unchanged, {failedCount} failed.");
        if (failedCount > 0 && !verbose)
        {
            CliOutput.Error("Run styly --verbose for exception details.");
        }
        return failedCount;
    }

    private static AdhocWorkspace CreateSemanticWorkspace()
    {
        AdhocWorkspace workspace = new();
        IEnumerable<PortableExecutableReference> references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator)
            .Where(path => !string.IsNullOrEmpty(path) && File.Exists(path))
            .Select(path => MetadataReference.CreateFromFile(path));

        _ = workspace.AddProject("StylyContext", LanguageNames.CSharp).WithMetadataReferences(references);

        return workspace;
    }

    private enum FormatResult { Changed, Unchanged, Failed }

    private static async Task<FormatResult> ProcessDocument(Document document, FormatOptions options, string filePath, bool verbose)
    {
        string fileName = Path.GetFileName(filePath);

        try
        {
            string originalText = (await document.GetTextAsync()).ToString();
            Document formattedDoc = await CodeFormatter.ReformatAsync(document, options);
            string newText = (await formattedDoc.GetTextAsync()).ToString();

            if (originalText != newText)
            {
                await File.WriteAllTextAsync(filePath, newText);
                if (verbose)
                {
                    AnsiConsole.MarkupLine($"  [green]Formatted:[/] {Markup.Escape(fileName)}");
                }
                return FormatResult.Changed;
            }
            if (verbose)
            {
                AnsiConsole.MarkupLine($"  [dim]Unchanged:[/] {Markup.Escape(fileName)}");
            }

            return FormatResult.Unchanged;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"  Failed:    {fileName} ({ex.Message})");
            if (verbose)
            {
                CliOutput.Error($"  Exception details for {filePath}:{Environment.NewLine}{ex}");
            }
            return FormatResult.Failed;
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
