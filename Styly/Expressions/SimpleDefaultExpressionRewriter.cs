using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Simplifies default(T) only where an explicit variable type supplies T.</summary>
internal sealed class SimpleDefaultExpressionRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitDefaultExpression(DefaultExpressionSyntax node)
    {
        // Do not alter overload resolution, var inference, comments, or directives.
        if (node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitDefaultExpression(node);
        }

        ITypeSymbol? declaredType = model.GetTypeInfo(declaration.Type).Type;
        ITypeSymbol? defaultType = model.GetTypeInfo(node.Type).Type;
        if (declaredType is null || defaultType is null ||
            declaredType.TypeKind == TypeKind.Error || defaultType.TypeKind == TypeKind.Error ||
            !SymbolEqualityComparer.Default.Equals(declaredType, defaultType))
        {
            return base.VisitDefaultExpression(node);
        }

        return SyntaxFactory.LiteralExpression(SyntaxKind.DefaultLiteralExpression,
            SyntaxFactory.Token(SyntaxKind.DefaultKeyword)).WithTriviaFrom(node);
    }
}
