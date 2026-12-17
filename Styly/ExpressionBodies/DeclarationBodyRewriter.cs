using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.ExpressionBodies;

/// <summary>Converts a conservative subset without moving comments or ref returns.</summary>
internal sealed class DeclarationBodyRewriter(ExpressionBodyOptions options) : CSharpSyntaxRewriter
{
    private static bool Safe(SyntaxNode node) => !node.ContainsDirectives &&
        !node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));

    private static bool SafeExpression(ExpressionSyntax? expression) =>
        expression is not null and not RefExpressionSyntax and not ThrowExpressionSyntax;

    private static bool IsVoidOrRef(TypeSyntax type) => type is RefTypeSyntax ||
        type is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword);

    private static BlockSyntax ReturnBody(ExpressionSyntax expression) =>
        SyntaxFactory.Block(SyntaxFactory.ReturnStatement(expression.WithoutTrivia()));

    private static BlockSyntax? VoidBody(ExpressionSyntax expression)
    {
        // Only syntax valid as a C# statement expression can be emitted as one.
        if (expression is not (InvocationExpressionSyntax or AssignmentExpressionSyntax or
            ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax or AwaitExpressionSyntax) &&
            !expression.IsKind(SyntaxKind.PreIncrementExpression) && !expression.IsKind(SyntaxKind.PreDecrementExpression) &&
            !expression.IsKind(SyntaxKind.PostIncrementExpression) && !expression.IsKind(SyntaxKind.PostDecrementExpression))
            return null;
        return SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(expression.WithoutTrivia()));
    }

    private static BlockSyntax? MethodBody(TypeSyntax returnType, ExpressionSyntax expression)
    {
        if (returnType is RefTypeSyntax) return null;
        if (expression is ThrowExpressionSyntax throwing)
            return SyntaxFactory.Block(SyntaxFactory.ThrowStatement(throwing.Expression.WithoutTrivia()));
        if (!SafeExpression(expression)) return null;
        return returnType is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
            ? VoidBody(expression) : ReturnBody(expression);
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        MethodDeclarationSyntax visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
        if (!options.UseBlockMethods || visited.ExpressionBody is null ||
            visited.Modifiers.Any(t => t.IsKind(SyntaxKind.AsyncKeyword)) || !Safe(node))
            return visited;
        BlockSyntax? body = MethodBody(visited.ReturnType, visited.ExpressionBody.Expression);
        return body is null ? visited : visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        ConstructorDeclarationSyntax visited = (ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!;
        if (!options.UseBlockConstructors || visited.ExpressionBody is null || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
            return visited;
        return visited.WithBody(SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(visited.ExpressionBody.Expression.WithoutTrivia())))
            .WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node)
    {
        OperatorDeclarationSyntax visited = (OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!;
        if (!options.UseBlockOperators || visited.ExpressionBody is null || IsVoidOrRef(visited.ReturnType) ||
            !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
            return visited;
        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
    {
        ConversionOperatorDeclarationSyntax visited = (ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!;
        if (!options.UseBlockOperators || visited.ExpressionBody is null || !Safe(node) || !SafeExpression(visited.ExpressionBody.Expression))
            return visited;
        return visited.WithBody(ReturnBody(visited.ExpressionBody.Expression)).WithExpressionBody(null).WithSemicolonToken(default);
    }

    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        LocalFunctionStatementSyntax visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
        if (!options.UseBlockLocalFunctions || visited.ExpressionBody is null ||
            visited.Modifiers.Any(t => t.IsKind(SyntaxKind.AsyncKeyword)) || !Safe(node))
            return visited;
        BlockSyntax? body = MethodBody(visited.ReturnType, visited.ExpressionBody.Expression);
        return body is null ? visited : visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default);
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
            return visited;

        ExpressionSyntax? expression = visited.Body.Statements[0] switch
        {
            ReturnStatementSyntax result when visited.IsKind(SyntaxKind.GetAccessorDeclaration) => result.Expression,
            ExpressionStatementSyntax statement when visited.IsKind(SyntaxKind.SetAccessorDeclaration) || visited.IsKind(SyntaxKind.InitAccessorDeclaration) => statement.Expression,
            _ => null
        };
        if (!SafeExpression(expression))
            return visited;
        // Ref-returning properties cannot use an ordinary expression-bodied getter.
        if (node.Parent?.Parent is PropertyDeclarationSyntax { Type: RefTypeSyntax } or IndexerDeclarationSyntax { Type: RefTypeSyntax })
            return visited;
        return visited.WithBody(null).WithExpressionBody(SyntaxFactory.ArrowExpressionClause(expression!.WithoutTrivia()))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
    }

    private static ExpressionSyntax? GetterExpression(AccessorListSyntax? list)
    {
        if (list?.Accessors.Count != 1)
            return null;
        AccessorDeclarationSyntax getter = list.Accessors[0];
        if (!getter.IsKind(SyntaxKind.GetAccessorDeclaration) || getter.AttributeLists.Count != 0 || getter.Modifiers.Count != 0 ||
            getter.Body?.Statements.Count != 1 || getter.Body.Statements[0] is not ReturnStatementSyntax result || !SafeExpression(result.Expression))
            return null;
        return result.Expression;
    }
}
