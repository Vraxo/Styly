using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Parentheses;

internal sealed class ParenthesesRewriter(ParenthesesOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        var visited = (BinaryExpressionSyntax)base.VisitBinaryExpression(node)!;
        return visited.WithLeft(Wrap(visited.Left)).WithRight(Wrap(visited.Right));
    }

    public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
    {
        if (options.RemoveSimpleOperandParentheses && node.Parent is BinaryExpressionSyntax &&
            node.Expression is IdentifierNameSyntax or LiteralExpressionSyntax && Safe(node))
            return node.Expression.WithTriviaFrom(node);
        return base.VisitParenthesizedExpression(node);
    }

    private ExpressionSyntax Wrap(ExpressionSyntax expression)
    {
        if (expression is not BinaryExpressionSyntax binary || !Safe(binary)) return expression;
        bool enabled = binary.Kind() switch
        {
            SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or
            SyntaxKind.DivideExpression or SyntaxKind.ModuloExpression => options.AddArithmeticClarity,
            SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression or SyntaxKind.GreaterThanExpression or
            SyntaxKind.GreaterThanOrEqualExpression or SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression => options.AddRelationalClarity,
            SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression or SyntaxKind.BitwiseAndExpression or
            SyntaxKind.BitwiseOrExpression or SyntaxKind.ExclusiveOrExpression or SyntaxKind.LeftShiftExpression or
            SyntaxKind.RightShiftExpression => options.AddOtherBinaryClarity,
            _ => false
        };
        return enabled ? SyntaxFactory.ParenthesizedExpression(binary.WithoutTrivia()).WithTriviaFrom(binary) : expression;
    }

    private static bool Safe(SyntaxNode node) => !node.ContainsDirectives && !node.DescendantTrivia().Any(t =>
        !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
}
