using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.ExpressionBodies;

/// <summary>Simplifies only getters bound to their own compiler-generated backing field.</summary>
internal sealed class SimplePropertyAccessorRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
    {
        if (!node.IsKind(SyntaxKind.GetAccessorDeclaration) ||
            node.Parent is not AccessorListSyntax { Parent: PropertyDeclarationSyntax property } list ||
            !list.Accessors.Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration) || a.IsKind(SyntaxKind.InitAccessorDeclaration)) ||
            node.ContainsDirectives || node.GetTrailingTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)) || node.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return base.VisitAccessorDeclaration(node);
        }

        ExpressionSyntax? expression = node.ExpressionBody?.Expression;
        if (node.Body?.Statements.Count == 1 && node.Body.Statements[0] is ReturnStatementSyntax result)
        {
            expression = result.Expression;
        }

        if (expression is null || model.GetSymbolInfo(expression).Symbol is not IFieldSymbol { IsImplicitlyDeclared: true } field ||
            !SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, model.GetDeclaredSymbol(property)))
        {
            return base.VisitAccessorDeclaration(node);
        }

        return node.WithBody(null).WithExpressionBody(null).WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken))
            .NormalizeWhitespace().WithLeadingTrivia(node.GetLeadingTrivia()).WithTrailingTrivia(SyntaxFactory.EndOfLine("\n"));
    }
}
