using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Styly.Cli;

/// <summary>Detect newly introduced compiler errors in a project-aware formatting pass.</summary>
internal static class CompilerSafety
{
    public static async Task<string?> FindNewErrorAsync(Document before, string output, CancellationToken cancellationToken)
    {
        var originalText = await before.GetTextAsync(cancellationToken);
        // Reparse the text rather than trusting constructed syntax nodes: language
        // version diagnostics are produced by the parser, not by SyntaxFactory.
        Document after = before.WithText(SourceText.From(output, originalText.Encoding));
        foreach (Project originalProject in before.Project.Solution.Projects.Where(p => p.SupportsCompilation))
        {
            Project updatedProject = after.Project.Solution.GetProject(originalProject.Id) ?? throw new InvalidOperationException("Formatted project disappeared from the solution.");
            Compilation original = await originalProject.GetCompilationAsync(cancellationToken) ?? throw new InvalidOperationException($"Could not compile original project {originalProject.Name}.");
            Compilation updated = await updatedProject.GetCompilationAsync(cancellationToken) ?? throw new InvalidOperationException($"Could not compile formatted project {updatedProject.Name}.");
            var existing = original.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error)
                .GroupBy(Key).ToDictionary(g => g.Key, g => g.Count());
            foreach (Diagnostic diagnostic in updated.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                var key = Key(diagnostic);
                if (!existing.TryGetValue(key, out int count) || count == 0)
                    return $"{originalProject.Name}: {diagnostic.Id}: {diagnostic.GetMessage(CultureInfo.InvariantCulture)}";
                existing[key] = count - 1;
            }
        }
        return null;
    }

    private static (string Id, string Message) Key(Diagnostic diagnostic) =>
        (diagnostic.Id, diagnostic.GetMessage(CultureInfo.InvariantCulture));
}
