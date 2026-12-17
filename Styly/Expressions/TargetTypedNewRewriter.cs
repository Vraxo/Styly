using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Uses target-typed new only when an explicit variable type exactly matches.</summary>
internal sealed class TargetTypedNewRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
    {
        if (node.SyntaxTree.Options is not CSharpParseOptions parseOptions || parseOptions.LanguageVersion < LanguageVersion.CSharp9 ||
            node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar || node.ArgumentList is null || node.ContainsDirectives ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
            return base.VisitObjectCreationExpression(node);

        ITypeSymbol? declaredType = model.GetTypeInfo(declaration.Type).Type;
        ITypeSymbol? createdType = model.GetTypeInfo(node).Type;
        if (declaredType is null || createdType is null ||
            declaredType.TypeKind == TypeKind.Error || createdType.TypeKind == TypeKind.Error ||
            !SymbolEqualityComparer.IncludeNullability.Equals(declaredType, createdType) ||
            model.GetSymbolInfo(node).Symbol is not IMethodSymbol { MethodKind: MethodKind.Constructor })
            return base.VisitObjectCreationExpression(node);

        return SyntaxFactory.ImplicitObjectCreationExpression(
            SyntaxFactory.Token(SyntaxKind.NewKeyword), node.ArgumentList, node.Initializer).WithTriviaFrom(node);
    }
}
