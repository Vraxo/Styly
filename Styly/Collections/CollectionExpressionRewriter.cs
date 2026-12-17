using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Collections;

// Restrict this transformation to explicitly typed, identical single-dimensional
// arrays. Collection expressions can select different constructors/builders, and
// have no natural type, so converting arbitrary collection creations is unsafe.
internal sealed class CollectionExpressionRewriter(SemanticModel semanticModel) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitArrayCreationExpression(ArrayCreationExpressionSyntax node)
    {
        if (node.SyntaxTree.Options is not CSharpParseOptions parseOptions ||
            parseOptions.LanguageVersion < LanguageVersion.CSharp12 ||
            node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar ||
            node.Type.RankSpecifiers.Count != 1 || node.Type.RankSpecifiers[0].Sizes.Count != 1 ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
            return base.VisitArrayCreationExpression(node);

        ITypeSymbol? sourceType = semanticModel.GetTypeInfo(node).Type;
        ITypeSymbol? declaredType = semanticModel.GetTypeInfo(declaration.Type).Type;
        if (sourceType is not IArrayTypeSymbol { Rank: 1 } || !SymbolEqualityComparer.Default.Equals(sourceType, declaredType))
            return base.VisitArrayCreationExpression(node);

        ExpressionSyntax size = node.Type.RankSpecifiers[0].Sizes[0];
        if (node.Initializer is null &&
            (size is not LiteralExpressionSyntax literal || !literal.IsKind(SyntaxKind.NumericLiteralExpression) || !Equals(literal.Token.Value, 0)))
            return base.VisitArrayCreationExpression(node);
        if (node.Initializer is not null && size is not OmittedArraySizeExpressionSyntax)
            return base.VisitArrayCreationExpression(node);

        var elements = node.Initializer is null
            ? default(SeparatedSyntaxList<CollectionElementSyntax>)
            : SyntaxFactory.SeparatedList<CollectionElementSyntax>(
                node.Initializer.Expressions.Select(e => SyntaxFactory.ExpressionElement(e.WithoutLeadingTrivia().WithoutTrailingTrivia())),
                Enumerable.Range(0, Math.Max(0, node.Initializer.Expressions.Count - 1))
                    .Select(_ => SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(SyntaxFactory.Space)));
        var expression = SyntaxFactory.CollectionExpression(elements);
        if (elements.Count > 0)
            expression = expression.WithOpenBracketToken(expression.OpenBracketToken.WithTrailingTrivia(SyntaxFactory.Space))
                .WithCloseBracketToken(expression.CloseBracketToken.WithLeadingTrivia(SyntaxFactory.Space));
        return expression.WithTriviaFrom(node);
    }
}
