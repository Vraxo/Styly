using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

internal sealed class PatternAndMethodGroupRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        if (!options.PreferIntegerOrPattern || !node.IsKind(SyntaxKind.LogicalOrExpression) || !Safe(node) || !UncapturedMethod(node) ||
            node.Left is not BinaryExpressionSyntax left || !left.IsKind(SyntaxKind.EqualsExpression) ||
            node.Right is not BinaryExpressionSyntax right || !right.IsKind(SyntaxKind.EqualsExpression) ||
            left.Left is not IdentifierNameSyntax first || right.Left is not IdentifierNameSyntax second ||
            left.Right is not LiteralExpressionSyntax a || right.Right is not LiteralExpressionSyntax b ||
            model.GetConstantValue(a) is not { HasValue: true, Value: int } || model.GetConstantValue(b) is not { HasValue: true, Value: int } ||
            model.GetSymbolInfo(first).Symbol is not IParameterSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Int32 } parameter ||
            !SymbolEqualityComparer.Default.Equals(parameter, model.GetSymbolInfo(second).Symbol))
        {
            return base.VisitBinaryExpression(node);
        }

        return SyntaxFactory.ParseExpression($"{first.WithoutTrivia()} is {a.WithoutTrivia()} or {b.WithoutTrivia()}").WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
    {
        if (!options.PreferStaticMethodGroup || !Safe(node) || node.Modifiers.Count != 0 || node.AttributeLists.Count != 0 ||
            node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } || declaration.Type.IsVar ||
            node.ExpressionBody is not InvocationExpressionSyntax invocation || invocation.ArgumentList.Arguments.Count != 1 ||
            invocation.ArgumentList.Arguments[0] is not { RefKindKeyword.RawKind: 0, Expression: IdentifierNameSyntax argument } ||
            invocation.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax typeName, Name: IdentifierNameSyntax } member ||
            model.GetSymbolInfo(argument).Symbol is not IParameterSymbol lambdaParameter ||
            !SymbolEqualityComparer.Default.Equals(lambdaParameter, model.GetDeclaredSymbol(node.Parameter)) ||
            model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { IsStatic: true, IsGenericMethod: false, ReturnsByRef: false, ReturnsByRefReadonly: false, Parameters.Length: 1 } method ||
            method.Parameters[0].RefKind != RefKind.None || method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.ConditionalAttribute") || method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().Count() != 1 ||
            !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(typeName).Symbol, method.ContainingType) ||
            model.GetTypeInfo(node).ConvertedType is not INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: { Parameters.Length: 1 } invoke } ||
            invoke.Parameters[0].RefKind != RefKind.None || !SymbolEqualityComparer.IncludeNullability.Equals(invoke.Parameters[0].Type, method.Parameters[0].Type) ||
            !SymbolEqualityComparer.IncludeNullability.Equals(invoke.ReturnType, method.ReturnType))
        {
            return base.VisitSimpleLambdaExpression(node);
        }

        return member.WithTriviaFrom(node);
    }

    private static bool UncapturedMethod(SyntaxNode node)
    {
        return node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Body: { } body } &&
        !body.DescendantNodes().Any(n => n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
