using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.ExpressionBodies;

/// <summary>Converts simple block lambdas only when their explicit variable target is a delegate.</summary>
internal sealed class LambdaBodyRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
    {
        if (!TryExpression(node, out ExpressionSyntax? expression))
        {
            return base.VisitSimpleLambdaExpression(node);
        }

        return node.WithBody(expression!.WithoutTrivia()).NormalizeWhitespace().WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
    {
        if (!TryExpression(node, out ExpressionSyntax? expression))
        {
            return base.VisitParenthesizedLambdaExpression(node);
        }

        return node.WithBody(expression!.WithoutTrivia()).NormalizeWhitespace().WithTriviaFrom(node);
    }

    private bool TryExpression(LambdaExpressionSyntax node, out ExpressionSyntax? expression)
    {
        expression = null;
        if (node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar || node.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword) || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) ||
            node.Block?.Statements.Count != 1 || node.Block.Statements[0] is not ReturnStatementSyntax { Expression: { } value } ||
            value is RefExpressionSyntax or ThrowExpressionSyntax ||
            model.GetTypeInfo(node).ConvertedType is not INamedTypeSymbol { TypeKind: TypeKind.Delegate })
        {
            return false;
        }

        expression = value;
        return true;
    }
}
