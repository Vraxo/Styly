using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

internal sealed class AdditionalSemanticStylesRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
    {
        if (!options.PreferStaticLiteralLambdas || !CanMakeStatic(node, node.Modifiers, node.ExpressionBody))
        {
            return base.VisitSimpleLambdaExpression(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.StaticKeyword)).NormalizeWhitespace().WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
    {
        if (!options.PreferStaticLiteralLambdas || !CanMakeStatic(node, node.Modifiers, node.ExpressionBody))
        {
            return base.VisitParenthesizedLambdaExpression(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.StaticKeyword)).NormalizeWhitespace().WithTriviaFrom(node);
    }

    private bool CanMakeStatic(LambdaExpressionSyntax node, SyntaxTokenList modifiers, ExpressionSyntax? expression)
    {
        return modifiers.Count == 0 && expression is LiteralExpressionSyntax && Safe(node) &&
        node.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } && !declaration.Type.IsVar &&
        model.GetTypeInfo(node).ConvertedType is INamedTypeSymbol { TypeKind: TypeKind.Delegate };
    }

    public override SyntaxNode? VisitConditionalExpression(ConditionalExpressionSyntax node)
    {
        if (!options.PreferCoalesceForNullParameter || !Safe(node) ||
            node.Condition is not IsPatternExpressionSyntax { Expression: IdentifierNameSyntax test, Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } ||
            node.WhenFalse is not IdentifierNameSyntax result || node.WhenTrue is not LiteralExpressionSyntax fallback ||
            !fallback.IsKind(SyntaxKind.StringLiteralExpression) ||
            model.GetSymbolInfo(test).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_String } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter, model.GetSymbolInfo(result).Symbol) ||
            model.GetTypeInfo(node).Type?.SpecialType != SpecialType.System_String ||
            node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { Body: { } body } ||
            body.DescendantNodes().Any(n => n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
        {
            return base.VisitConditionalExpression(node);
        }

        return SyntaxFactory.BinaryExpression(SyntaxKind.CoalesceExpression, result.WithoutTrivia(), fallback.WithoutTrivia())
            .NormalizeWhitespace().WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        if (!options.PreferUnboundGenericInNameof || !Safe(node) || node.Expression is not IdentifierNameSyntax { Identifier.ValueText: "nameof" } ||
            node.ArgumentList.Arguments.Count != 1 || node.ArgumentList.Arguments[0].Expression is not GenericNameSyntax generic ||
            model.GetSymbolInfo(generic).Symbol is not INamedTypeSymbol type || type.Arity == 0 ||
            model.GetConstantValue(node) is not { HasValue: true, Value: string value } || value != type.Name)
        {
            return base.VisitInvocationExpression(node);
        }

        var omitted = Enumerable.Range(0, type.Arity).Select(_ => (TypeSyntax)SyntaxFactory.OmittedTypeArgument());
        GenericNameSyntax replacement = generic.WithTypeArgumentList(SyntaxFactory.TypeArgumentList(SyntaxFactory.SeparatedList(omitted)));
        return node.ReplaceNode(generic, replacement).NormalizeWhitespace().WithTriviaFrom(node);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Any(t =>
        !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
