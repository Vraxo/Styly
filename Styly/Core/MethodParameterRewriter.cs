using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Core;

/// <summary>
/// Restores multi-line parameter lists on methods, constructors, operators, and local functions.
/// NormalizeWhitespace flattens them; LayoutAnnotator marks the ones that were multi-line before formatting.
/// </summary>
internal sealed class MethodParameterRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitParameterList(ParameterListSyntax node)
    {
        ParameterListSyntax visited = (ParameterListSyntax)base.VisitParameterList(node)!;
        if (node.Parent is not (BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax) ||
            !visited.HasAnnotations(LayoutAnnotator.MultiLineParameterListAnnotationKind) ||
            !ParameterListLayout.CanReflow(visited))
        {
            return visited;
        }

        return ParameterListLayout.Reflow(visited, node.Parent);
    }
}
