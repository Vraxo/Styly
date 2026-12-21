using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.ExpressionBodies;

/// <summary>Converts a conservative subset without moving comments or ref returns.</summary>
internal sealed class DeclarationBodyRewriter(ExpressionBodyOptions options) : CSharpSyntaxRewriter
{
    private static bool Safe(SyntaxNode node)
    {
        return !node.ContainsDirectives &&
        !node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }

    private static bool SafeExpression(ExpressionSyntax? expression)
    {
        return expression is not null and not RefExpressionSyntax and not ThrowExpressionSyntax;
    }

    private static bool IsVoidOrRef(TypeSyntax type)
    {
        return type is RefTypeSyntax ||
        (type is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword));
    }

    private static BlockSyntax ReturnBody(ExpressionSyntax expression)
    {
        return SyntaxFactory.Block(SyntaxFactory.ReturnStatement(expression.WithoutTrivia()));
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        MethodDeclarationSyntax visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
        if (!options.UseBlockMethods || visited.ExpressionBody is null || IsVoidOrRef(visited.ReturnType) ||
            visited.Modifiers.Any(t => t.IsKind(SyntaxKind.AsyncKeyword)) || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
        {
            return visited;
        }

        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        ConstructorDeclarationSyntax visited = (ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!;
        if (!options.UseBlockConstructors || visited.ExpressionBody is null || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
        {
            return visited;
        }

        return visited.WithBody(SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(visited.ExpressionBody.Expression.WithoutTrivia())))
            .WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node)
    {
        OperatorDeclarationSyntax visited = (OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!;
        if (!options.UseBlockOperators || visited.ExpressionBody is null || IsVoidOrRef(visited.ReturnType) ||
            !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
        {
            return visited;
        }

        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
    {
        ConversionOperatorDeclarationSyntax visited = (ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!;
        if (!options.UseBlockOperators || visited.ExpressionBody is null || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
        {
            return visited;
        }

        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        LocalFunctionStatementSyntax visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
        if (!options.UseBlockLocalFunctions || visited.ExpressionBody is null || IsVoidOrRef(visited.ReturnType) ||
            visited.Modifiers.Any(t => t.IsKind(SyntaxKind.AsyncKeyword)) || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
        {
            return visited;
        }

        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        if (options.UseExpressionProperties && node.Initializer is null && node.Type is not RefTypeSyntax && Safe(node) &&
            GetterExpression(node.AccessorList) is ExpressionSyntax expression)
        {
            return node.WithAccessorList(null).WithExpressionBody(SyntaxFactory.ArrowExpressionClause(expression.WithoutTrivia()))
                .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
        }
        return base.VisitPropertyDeclaration(node);
    }

    public override SyntaxNode? VisitIndexerDeclaration(IndexerDeclarationSyntax node)
    {
        if (options.UseExpressionIndexers && node.Type is not RefTypeSyntax && Safe(node) &&
            GetterExpression(node.AccessorList) is ExpressionSyntax expression)
        {
            return node.WithAccessorList(null).WithExpressionBody(SyntaxFactory.ArrowExpressionClause(expression.WithoutTrivia()))
                .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
        }
        return base.VisitIndexerDeclaration(node);
    }

    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
    {
        AccessorDeclarationSyntax visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;
        if (!options.UseExpressionAccessors ||
            node.Parent?.Parent is not (PropertyDeclarationSyntax or IndexerDeclarationSyntax) ||
            visited.Body?.Statements.Count != 1 || !Safe(node))
        {
            return visited;
        }

        ExpressionSyntax? expression = visited.Body.Statements[0] switch
        {
            ReturnStatementSyntax result when visited.IsKind(SyntaxKind.GetAccessorDeclaration) => result.Expression,
            ExpressionStatementSyntax statement when visited.IsKind(SyntaxKind.SetAccessorDeclaration) || visited.IsKind(SyntaxKind.InitAccessorDeclaration) => statement.Expression,
            _ => null
        };
        if (!SafeExpression(expression))
        {
            return visited;
        }
        // Ref-returning properties cannot use an ordinary expression-bodied getter.
        if (node.Parent?.Parent is PropertyDeclarationSyntax { Type: RefTypeSyntax } or IndexerDeclarationSyntax { Type: RefTypeSyntax })
        {
            return visited;
        }

        return visited.WithBody(null).WithExpressionBody(SyntaxFactory.ArrowExpressionClause(expression!.WithoutTrivia()))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
    }

    private static ExpressionSyntax? GetterExpression(AccessorListSyntax? list)
    {
        if (list?.Accessors.Count != 1)
        {
            return null;
        }

        AccessorDeclarationSyntax getter = list.Accessors[0];
        if (!getter.IsKind(SyntaxKind.GetAccessorDeclaration) || getter.AttributeLists.Count != 0 || getter.Modifiers.Count != 0 ||
            getter.Body?.Statements.Count != 1 || getter.Body.Statements[0] is not ReturnStatementSyntax result || !SafeExpression(result.Expression))
        {
            return null;
        }

        return result.Expression;
    }
}
