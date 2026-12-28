using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Removes redundant ToString only from non-null string literals in interpolation.</summary>
internal sealed class SimplifiedInterpolationRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitInterpolation(InterpolationSyntax node)
    {
        if (node.Expression is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax { Expression: LiteralExpressionSyntax literal, Name.Identifier.ValueText: "ToString" } } invocation ||
            !literal.IsKind(SyntaxKind.StringLiteralExpression) || invocation.ContainsDirectives ||
            invocation.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitInterpolation(node);
        }

        return node.WithExpression(literal.WithTriviaFrom(invocation));
    }
}
