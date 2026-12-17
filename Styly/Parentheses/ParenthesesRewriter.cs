using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Parentheses;

internal sealed class ParenthesesRewriter(ParenthesesOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        var visited = (BinaryExpressionSyntax)base.VisitBinaryExpression(node)!;
        return visited.WithLeft(Wrap(visited.Left, visited.Kind())).WithRight(Wrap(visited.Right, visited.Kind()));
    }

    public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
    {
        if (options.RemoveSimpleOperandParentheses && node.Parent is BinaryExpressionSyntax &&
            node.Expression is IdentifierNameSyntax or LiteralExpressionSyntax && Safe(node))
            return node.Expression.WithTriviaFrom(node);
        return base.VisitParenthesizedExpression(node);
    }

    private ExpressionSyntax Wrap(ExpressionSyntax expression, SyntaxKind parentKind)
    {
        if (expression is not BinaryExpressionSyntax binary || !Safe(binary)) return expression;
        (int category, int precedence) = Classify(binary.Kind());
        (int parentCategory, int parentPrecedence) = Classify(parentKind);
        // Do not parenthesize same-precedence chains or comparisons simply
        // because they are operands of &&/||. Those are unnecessary under the
        // SDK's always-for-clarity preference and can accumulate on large trees.
        if (category == 0 || category != parentCategory || precedence == parentPrecedence)
            return expression;
        bool enabled = category switch
        {
            1 => options.AddArithmeticClarity,
            2 => options.AddRelationalClarity,
            3 => options.AddOtherBinaryClarity,
            _ => false
        };
        return enabled ? SyntaxFactory.ParenthesizedExpression(binary.WithoutTrivia()).WithTriviaFrom(binary) : expression;
    }

    private static (int Category, int Precedence) Classify(SyntaxKind kind) => kind switch
    {
        SyntaxKind.AddExpression or SyntaxKind.SubtractExpression => (1, 1),
        SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or SyntaxKind.ModuloExpression => (1, 2),
        SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression => (2, 1),
        SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression or
            SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression => (2, 2),
        SyntaxKind.LogicalOrExpression => (3, 1),
        SyntaxKind.LogicalAndExpression => (3, 2),
        SyntaxKind.BitwiseOrExpression => (3, 3),
        SyntaxKind.ExclusiveOrExpression => (3, 4),
        SyntaxKind.BitwiseAndExpression => (3, 5),
        SyntaxKind.LeftShiftExpression or SyntaxKind.RightShiftExpression or SyntaxKind.UnsignedRightShiftExpression => (3, 6),
        _ => (0, 0)
    };

    private static bool Safe(SyntaxNode node) => !node.ContainsDirectives && !node.DescendantTrivia().Any(t =>
        !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
}
