using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

internal sealed class AdditionalSyntacticStylesRewriter(ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitIsPatternExpression(IsPatternExpressionSyntax node)
    {
        if (options.PreferNullCheckOverObjectTypeCheck && node.Expression is IdentifierNameSyntax &&
            node.Pattern is TypePatternSyntax { Type: PredefinedTypeSyntax type } && type.Keyword.IsKind(SyntaxKind.ObjectKeyword) && Safe(node) && !InsideLambda(node))
        {
            return SyntaxFactory.ParseExpression($"{node.Expression.WithoutTrivia()} is not null").WithTriviaFrom(node);
        }

        return base.VisitIsPatternExpression(node);
    }

    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        if (options.PreferNullCheckOverObjectTypeCheck && node.IsKind(SyntaxKind.IsExpression) && node.Left is IdentifierNameSyntax &&
            node.Right is PredefinedTypeSyntax type && type.Keyword.IsKind(SyntaxKind.ObjectKeyword) && Safe(node) && !InsideLambda(node))
        {
            return SyntaxFactory.ParseExpression($"{node.Left.WithoutTrivia()} is not null").WithTriviaFrom(node);
        }

        return base.VisitBinaryExpression(node);
    }

    public override SyntaxNode? VisitReturnStatement(ReturnStatementSyntax node)
    {
        if (!options.PreferIfOverBooleanConditionalReturn ||
            node.Expression is not ConditionalExpressionSyntax conditional || conditional.Condition is not IdentifierNameSyntax || node.Parent is not BlockSyntax || !Safe(node) ||
            !IsBooleanLiteral(conditional.WhenTrue) || !IsBooleanLiteral(conditional.WhenFalse))
        {
            return base.VisitReturnStatement(node);
        }

        return SyntaxFactory.IfStatement(conditional.Condition.WithoutTrivia(),
                SyntaxFactory.ReturnStatement(conditional.WhenTrue.WithoutTrivia()),
                SyntaxFactory.ElseClause(SyntaxFactory.ReturnStatement(conditional.WhenFalse.WithoutTrivia())))
            .WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        if (!options.PreferStaticLiteralLocalFunctions || node.Modifiers.Count != 0 || node.AttributeLists.Count != 0 ||
            node.TypeParameterList is not null || node.ParameterList.Parameters.Count != 0 ||
            node.ReturnType is not PredefinedTypeSyntax || !Safe(node))
        {
            return base.VisitLocalFunctionStatement(node);
        }

        ExpressionSyntax? value = node.ExpressionBody?.Expression;
        if (node.Body is { Statements.Count: 1 } && node.Body.Statements[0] is ReturnStatementSyntax result)
        {
            value = result.Expression;
        }

        if (value is not LiteralExpressionSyntax)
        {
            return base.VisitLocalFunctionStatement(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.StaticKeyword)).WithTriviaFrom(node);
    }

    private static bool InsideLambda(SyntaxNode n)
    {
        return n.Ancestors().Any(a => a is AnonymousFunctionExpressionSyntax);
    }

    private static bool IsBooleanLiteral(ExpressionSyntax e)
    {
        return e.IsKind(SyntaxKind.TrueLiteralExpression) || e.IsKind(SyntaxKind.FalseLiteralExpression);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Any(t =>
            !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
