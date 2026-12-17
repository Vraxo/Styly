using Microsoft.Build.Locator;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace Styly.Cli;

/// <summary>Explicit, fail-closed MSBuild context for project or solution formatting.</summary>
internal sealed class ProjectSemanticContext(MSBuildWorkspace workspace, Project project, Dictionary<DocumentId, string> documents) : IDisposable
{
    private static readonly object LocatorLock = new();
    public Project Project { get; } = project;
    public Dictionary<DocumentId, string> Documents { get; } = documents;

    public static async Task<ProjectSemanticContext> LoadAsync(string path, bool isSolution, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath) || (isSolution
            ? !(fullPath.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) || fullPath.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            : !fullPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(isSolution ? "--solution must name an existing .sln or .slnx file." : "--project must name an existing .csproj file.");
        lock (LocatorLock)
        {
            if (!MSBuildLocator.IsRegistered)
                MSBuildLocator.RegisterDefaults();
        }

        if (!isSolution) RejectMultipleTargetFrameworks(fullPath);
        MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        List<string> failures = [];
        workspace.WorkspaceFailed += (_, args) => { lock (failures) failures.Add(args.Diagnostic.Message); };
        try
        {
            Solution solution;
            Project? selectedProject = null;
            if (isSolution)
                solution = await workspace.OpenSolutionAsync(fullPath, cancellationToken: cancellationToken);
            else
            {
                selectedProject = await workspace.OpenProjectAsync(fullPath, cancellationToken: cancellationToken);
                solution = selectedProject.Solution;
            }
            lock (failures)
            {
                if (failures.Count != 0)
                    throw new InvalidOperationException("MSBuild workspace reported problems: " + string.Join("; ", failures));
            }
            if (isSolution)
            {
                foreach (Project project in solution.Projects)
                {
                    if (project.Language != LanguageNames.CSharp || project.FilePath is null || !project.FilePath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"Unsupported solution project: {project.Name}. Only C# projects are supported.");
                    RejectMultipleTargetFrameworks(project.FilePath);
                }
            }
            IEnumerable<Project> candidates = isSolution ? solution.Projects : [selectedProject!];
            var comparison = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var documentsByPath = candidates.SelectMany(p => p.Documents).Where(d => d.FilePath is not null)
                .GroupBy(d => Path.GetFullPath(d.FilePath!), comparison)
                .ToDictionary(g => g.Key, g => g.ToArray(), comparison);
            Dictionary<DocumentId, string> documents = [];
            foreach (string pathToFormat in paths)
            {
                string absolute = Path.GetFullPath(pathToFormat);
                if (!documentsByPath.TryGetValue(absolute, out Document[]? matches) || matches.Length != 1)
                    throw new InvalidOperationException($"Matched file must appear exactly once in the selected {(isSolution ? "solution" : "project")}: {pathToFormat}");
                documents.Add(matches[0].Id, absolute);
            }
            Project first = selectedProject ?? solution.Projects.FirstOrDefault() ?? throw new InvalidOperationException("The solution contains no C# projects.");
            return new ProjectSemanticContext(workspace, first, documents);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    // MSBuild types must not be JIT-loaded until the SDK resolver is registered.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RejectMultipleTargetFrameworks(string path)
    {
        using Microsoft.Build.Evaluation.ProjectCollection collection = new();
        var evaluation = collection.LoadProject(path);
        string frameworks = evaluation.GetPropertyValue("TargetFrameworks");
        if (frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > 1)
            throw new InvalidOperationException($"Multi-targeted projects are not supported: {path}. Formatting must account for every target framework.");
    }

    public void Dispose() => workspace.Dispose();
}
