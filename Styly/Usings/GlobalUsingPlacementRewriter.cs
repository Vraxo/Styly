using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Usings;

/// <summary>Moves global-qualified imports only where no source name binding can change.</summary>
internal sealed class GlobalUsingPlacementRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitCompilationUnit(CompilationUnitSyntax node)
    {
        if (node.Members.Count != 1 || node.Members[0] is not BaseNamespaceDeclarationSyntax ns ||
            node.Usings.Count != 0 || node.Externs.Count != 0 || node.AttributeLists.Count != 0 ||
            ns.Usings.Count == 0 || ns.Externs.Count != 0 || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) ||
            ns.Usings.Any(u => u.Alias is not null || u.StaticKeyword != default || u.GlobalKeyword != default ||
                u.Name is null || !u.Name.ToString().StartsWith("global::", StringComparison.Ordinal)) ||
            ns.Members.SelectMany(m => m.DescendantNodesAndSelf()).Any(n => n is NameSyntax or BaseNamespaceDeclarationSyntax))
        {
            return base.VisitCompilationUnit(node);
        }

        BaseNamespaceDeclarationSyntax updated = ns.WithUsings(default);
        return node.WithUsings(ns.Usings).WithMembers(node.Members.Replace(ns, updated));
    }
}
