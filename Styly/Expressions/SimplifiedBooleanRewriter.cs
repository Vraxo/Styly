using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Simplifies bool comparisons only when the non-literal operand is definitely bool.</summary>
internal sealed class SimplifiedBooleanRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        if ((!node.IsKind(SyntaxKind.EqualsExpression) && !node.IsKind(SyntaxKind.NotEqualsExpression)) ||
            node.ContainsDirectives || node.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitBinaryExpression(node);
        }

        static bool IsBooleanLiteral(ExpressionSyntax e)
        {
            return e.IsKind(SyntaxKind.TrueLiteralExpression) || e.IsKind(SyntaxKind.FalseLiteralExpression);
        }

        bool leftLiteral = IsBooleanLiteral(node.Left);
        bool rightLiteral = IsBooleanLiteral(node.Right);
        if (leftLiteral == rightLiteral)
        {
            return base.VisitBinaryExpression(node);
        }

        ExpressionSyntax literal = leftLiteral ? node.Left : node.Right;
        ExpressionSyntax expression = leftLiteral ? node.Right : node.Left;
        ITypeSymbol? type = model.GetTypeInfo(expression).Type;
        if (type?.SpecialType != SpecialType.System_Boolean)
        {
            return base.VisitBinaryExpression(node);
        }

        bool negate = literal.IsKind(SyntaxKind.TrueLiteralExpression) == node.IsKind(SyntaxKind.NotEqualsExpression);
        ParenthesizedExpressionSyntax parenthesized = SyntaxFactory.ParenthesizedExpression(expression.WithoutTrivia());
        ExpressionSyntax replacement = negate
            ? SyntaxFactory.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, parenthesized)
            : parenthesized;
        return replacement.WithTriviaFrom(node);
    }
}
