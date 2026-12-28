using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Flattens one-property nested property patterns, without moving comments.</summary>
internal sealed class ExtendedPropertyPatternRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitSubpattern(SubpatternSyntax node)
    {
        var visited = (SubpatternSyntax)base.VisitSubpattern(node)!;
        if (node.ContainsDirectives || node.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) ||
            visited.NameColon?.Name is not IdentifierNameSyntax outer ||
            visited.Pattern is not RecursivePatternSyntax { Type: null, Designation: null, PositionalPatternClause: null, PropertyPatternClause: { Subpatterns.Count: 1 } properties } ||
            properties.Subpatterns[0] is not { NameColon.Name: IdentifierNameSyntax inner } nested)
        {
            return visited;
        }

        // Parse a fresh property pattern so Roslyn constructs its extended member path.
        string text = $"{{ {outer.Identifier.Text}.{inner.Identifier.Text}: {nested.Pattern.WithoutTrivia()} }}";
        if (SyntaxFactory.ParseExpression($"__value is {text}") is not IsPatternExpressionSyntax { Pattern: RecursivePatternSyntax { PropertyPatternClause.Subpatterns.Count: 1 } parsed } || parsed.ContainsDiagnostics)
        {
            return visited;
        }

        return parsed.PropertyPatternClause!.Subpatterns[0].WithTriviaFrom(visited);
    }
}
