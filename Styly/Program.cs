using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.FileSystemGlobbing;
using Spectre.Console;
using Spectre.Console.Cli;
using Styly.Configuration;
using Styly.Core;
using System.ComponentModel;
using System.Text.Json;
using Tomlyn;

namespace Styly;

/// <summary>
/// A .NET code formatter. Automatically finds .styly.toml and processes C# files.
/// </summary>
public static class Program
{
    public static Task<int> Main(string[] args)
    {
        CommandApp<ProjectFormatCommand> app = new();
        app.WithDescription("A .NET code formatter. Automatically finds .styly.toml and processes C# files.");

        app.Configure(config =>
        {
            config.SetApplicationName("styly");
            config.UseAssemblyInformationalVersion();
            config.AddCommand<FormatCommand>("format")
                .WithDescription("Formats a single file without project context.");
            config.AddCommand<InstallPathCommand>("install-path")
                .WithDescription("Adds the tool to the user's PATH.");
        });

        return app.RunAsync(args);
    }
}

/// <summary>
/// Formats the C# files matched by the nearest .styly.toml file.
/// </summary>
public sealed class ProjectFormatCommand : AsyncCommand
{
    /// <inheritdoc />
    public override async Task<int> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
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

        int failedCount = await ProcessAllAsync(config, filePaths, project, cancellationToken);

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

    private static async Task<int> ProcessAllAsync(StylyConfig config, List<string> filePaths, Project project, CancellationToken cancellationToken)
    {
        Dictionary<DocumentId, string> documentIds = [];

        foreach (string path in filePaths)
        {
            SourceText sourceText = SourceText.From(await File.ReadAllTextAsync(path, cancellationToken));
            Document document = project.AddDocument(Path.GetFileName(path), sourceText, filePath: path);
            project = document.Project;

            documentIds.Add(document.Id, path);
        }

        AnsiConsole.MarkupLine("Formatting files...");

        int failedCount = 0;

        foreach (KeyValuePair<DocumentId, string> entry in documentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Document doc = project.GetDocument(entry.Key)!;
            bool succeeded = await ProcessDocument(doc, config.Format, entry.Value);
            if (!succeeded)
            {
                failedCount++;
            }

            project = doc.Project.Solution.GetProject(project.Id)!;
        }

        AnsiConsole.MarkupLine("[green]Done.[/]");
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

    private static async Task<bool> ProcessDocument(Document document, FormatOptions options, string filePath)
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
                AnsiConsole.MarkupLine($"  [green]Formatted:[/] {Markup.Escape(fileName)}");
            }
            else
            {
                AnsiConsole.MarkupLine($"  [dim]Unchanged:[/] {Markup.Escape(fileName)}");
            }

            return true;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"  Failed:    {fileName} ({ex.Message})");
            return false;
        }
    }

    private static StylyConfig LoadConfig(string path)
    {
        string toml = File.ReadAllText(path);
        TomlSerializerOptions options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        return TomlSerializer.Deserialize<StylyConfig>(toml, options) ?? new StylyConfig();
    }

    private static string? FindConfigFile(string dir)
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

/// <summary>
/// Formats a single file without project context.
/// </summary>
public sealed class FormatCommand : AsyncCommand<FormatSettings>
{
    /// <inheritdoc />
    public override async Task<int> ExecuteAsync(CommandContext context, FormatSettings settings, CancellationToken cancellationToken)
    {
        FileInfo file = new(settings.File!);

        AnsiConsole.MarkupLine($"Processing [bold]{Markup.Escape(file.Name)}[/]...");

        try
        {
            string source = await File.ReadAllTextAsync(file.FullName, cancellationToken);
            string formatted = await CodeFormatter.ReformatScriptAsync(source, new FormatOptions { Namespace = settings.NamespaceFormat });

            if (source != formatted)
            {
                await File.WriteAllTextAsync(file.FullName, formatted, cancellationToken);
                AnsiConsole.MarkupLine("  [green]Status: Formatted[/]");
            }
            else
            {
                AnsiConsole.MarkupLine("  [dim]Status: Unchanged[/]");
            }

            return 0;
        }
        catch (Exception ex)
        {
            CliOutput.Error($"  Failed: {file.Name} ({ex.Message})");
            return 1;
        }
    }
}

/// <summary>
/// Settings for the format command.
/// </summary>
public sealed class FormatSettings : CommandSettings
{
    /// <summary>The C# file to format.</summary>
    [CommandArgument(0, "<file>")]
    [Description("The C# file to format.")]
    public string? File { get; set; }

    /// <summary>Namespace format override.</summary>
    [CommandOption("--namespace-format <format>")]
    [Description("Namespace format override.")]
    [DefaultValue(NamespaceFormat.File)]
    public NamespaceFormat NamespaceFormat { get; set; } = NamespaceFormat.File;

    /// <inheritdoc />
    public override ValidationResult Validate()
    {
        if (string.IsNullOrWhiteSpace(File))
        {
            return ValidationResult.Error("Missing required argument '<file>'.");
        }

        if (!System.IO.File.Exists(File))
        {
            return ValidationResult.Error($"File '{File}' does not exist.");
        }

        return ValidationResult.Success();
    }
}

/// <summary>
/// Adds the tool to the user's PATH.
/// </summary>
public sealed class InstallPathCommand : Command
{
    /// <inheritdoc />
    public override int Execute(CommandContext context, CancellationToken cancellationToken)
    {
        return CliInstaller.InstallPath();
    }
}
