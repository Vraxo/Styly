using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Removes explicit lambda parameter types only for exactly matching delegate variable targets.</summary>
internal sealed class ImplicitLambdaParameterRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
    {
        if (node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } } ||
            declaration.Type.IsVar || node.ContainsDirectives || node.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) ||
            model.GetTypeInfo(node).ConvertedType is not INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: { } invoke } ||
            invoke.Parameters.Length != node.ParameterList.Parameters.Count || invoke.Parameters.Length == 0)
        {
            return base.VisitParenthesizedLambdaExpression(node);
        }

        for (int i = 0; i < invoke.Parameters.Length; i++)
        {
            var parameter = node.ParameterList.Parameters[i];
            if (parameter.Type is null || parameter.Modifiers.Count != 0 || parameter.AttributeLists.Count != 0 ||
                parameter.Default is not null || invoke.Parameters[i].RefKind != RefKind.None ||
                !SymbolEqualityComparer.IncludeNullability.Equals(model.GetTypeInfo(parameter.Type).Type, invoke.Parameters[i].Type))
            {
                return base.VisitParenthesizedLambdaExpression(node);
            }
        }
        var parameters = node.ParameterList.Parameters.Select(p => p.WithType(null).WithIdentifier(p.Identifier.WithLeadingTrivia(default(SyntaxTriviaList))));
        return node.WithParameterList(node.ParameterList.WithParameters(SyntaxFactory.SeparatedList(parameters)))
            .NormalizeWhitespace().WithTriviaFrom(node);
    }
}
