using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Replaces verified System.Object.ReferenceEquals(x, null) with a null pattern.</summary>
internal sealed class ReferenceEqualsNullRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        if (node.ArgumentList.Arguments.Count != 2 || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitInvocationExpression(node);
        }

        ArgumentSyntax first = node.ArgumentList.Arguments[0];
        ArgumentSyntax second = node.ArgumentList.Arguments[1];
        if (first.NameColon is not null || second.NameColon is not null ||
            !first.RefKindKeyword.IsKind(SyntaxKind.None) || !second.RefKindKeyword.IsKind(SyntaxKind.None))
        {
            return base.VisitInvocationExpression(node);
        }

        bool firstNull = first.Expression.IsKind(SyntaxKind.NullLiteralExpression);
        bool secondNull = second.Expression.IsKind(SyntaxKind.NullLiteralExpression);
        if (firstNull == secondNull)
        {
            return base.VisitInvocationExpression(node);
        }

        if (model.GetSymbolInfo(node).Symbol is not IMethodSymbol method ||
            !method.IsStatic || method.Name != "ReferenceEquals" ||
            method.ContainingType.SpecialType != SpecialType.System_Object)
        {
            return base.VisitInvocationExpression(node);
        }

        ExpressionSyntax expression = firstNull ? second.Expression : first.Expression;
        ITypeSymbol? type = model.GetTypeInfo(expression).Type;
        if (type is null || type.TypeKind is TypeKind.Error or TypeKind.Dynamic or TypeKind.Pointer or TypeKind.FunctionPointer || type.IsRefLikeType)
        {
            return base.VisitInvocationExpression(node);
        }

        IsPatternExpressionSyntax pattern = SyntaxFactory.IsPatternExpression(
            expression.WithoutTrivia(),
            SyntaxFactory.Token(SyntaxKind.IsKeyword).WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space),
            SyntaxFactory.ConstantPattern(SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)));
        // Parentheses preserve precedence in expressions such as !ReferenceEquals(...).
        return SyntaxFactory.ParenthesizedExpression(pattern).WithTriviaFrom(node);
    }
}
