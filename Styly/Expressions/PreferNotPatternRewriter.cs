using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Converts supported negated is-pattern expressions to a not pattern.</summary>
internal sealed class PreferNotPatternRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
    {
        if (!node.IsKind(SyntaxKind.LogicalNotExpression) ||
            node.Operand is not ParenthesizedExpressionSyntax { Expression: IsPatternExpressionSyntax pattern } ||
            node.ContainsDirectives || pattern.Pattern is BinaryPatternSyntax or UnaryPatternSyntax ||
            node.DescendantNodes().OfType<VariableDesignationSyntax>().Any() ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitPrefixUnaryExpression(node);
        }

        UnaryPatternSyntax notPattern = SyntaxFactory.UnaryPattern(
            SyntaxFactory.Token(SyntaxKind.NotKeyword).WithTrailingTrivia(SyntaxFactory.Space),
            pattern.Pattern.WithoutLeadingTrivia());
        IsPatternExpressionSyntax result = pattern.WithPattern(notPattern).WithoutTrivia();
        // Parentheses preserve precedence wherever the original negation appeared.
        return SyntaxFactory.ParenthesizedExpression(result).WithTriviaFrom(node);
    }
}
