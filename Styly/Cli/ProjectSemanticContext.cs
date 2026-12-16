using Microsoft.Build.Locator;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace Styly.Cli;

/// <summary>Explicit, fail-closed MSBuild project context for project formatting.</summary>
internal sealed class ProjectSemanticContext(MSBuildWorkspace workspace, Project project, Dictionary<DocumentId, string> documents) : IDisposable
{
    private static readonly object LocatorLock = new();
    public Project Project { get; } = project;
    public Dictionary<DocumentId, string> Documents { get; } = documents;

    public static async Task<ProjectSemanticContext> LoadAsync(string projectPath, IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(projectPath);
        if (!File.Exists(fullPath) || !fullPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("--project must name an existing .csproj file.");
        lock (LocatorLock)
        {
            if (!MSBuildLocator.IsRegistered)
                MSBuildLocator.RegisterDefaults();
        }

        // MSBuildWorkspace otherwise silently picks one target framework. A file
        // can compile differently under each target, so one context cannot safely
        // stand in for all of them.
        RejectMultipleTargetFrameworks(fullPath);
        MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        List<string> failures = [];
        workspace.WorkspaceFailed += (_, args) => { lock (failures) failures.Add(args.Diagnostic.Message); };
        try
        {
            Project project = await workspace.OpenProjectAsync(fullPath, cancellationToken: cancellationToken);
            if (failures.Count != 0)
                throw new InvalidOperationException("MSBuild workspace reported problems: " + string.Join("; ", failures));
            var comparison = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var documentsByPath = project.Documents.Where(d => d.FilePath is not null)
                .GroupBy(d => Path.GetFullPath(d.FilePath!), comparison)
                .ToDictionary(g => g.Key, g => g.ToArray(), comparison);
            Dictionary<DocumentId, string> documents = [];
            foreach (string path in paths)
            {
                string absolute = Path.GetFullPath(path);
                if (!documentsByPath.TryGetValue(absolute, out Document[]? matches) || matches.Length != 1)
                    throw new InvalidOperationException($"Matched file must appear exactly once in the selected project: {path}");
                documents.Add(matches[0].Id, absolute);
            }
            return new ProjectSemanticContext(workspace, project, documents);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    // Keep MSBuild types out of the caller's JIT-compiled method until after
    // MSBuildLocator has registered the SDK assembly resolver.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RejectMultipleTargetFrameworks(string path)
    {
        using Microsoft.Build.Evaluation.ProjectCollection collection = new();
        var evaluation = collection.LoadProject(path);
        string frameworks = evaluation.GetPropertyValue("TargetFrameworks");
        if (frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > 1)
            throw new InvalidOperationException("Multi-targeted projects are not supported by --project: formatting must account for every target framework.");
    }

    public void Dispose() => workspace.Dispose();
}
