using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Merges simple side-effect-free field/Add statements into creation initializers.</summary>
internal sealed class InitializerMergeRewriter(SemanticModel model, ExpressionOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        var visited = (BlockSyntax)base.VisitBlock(node)!;
        var output = new List<StatementSyntax>();
        for (int i = 0; i < node.Statements.Count; i++)
        {
            if (i + 1 < node.Statements.Count && TryMerge(node.Statements[i], node.Statements[i + 1], out LocalDeclarationStatementSyntax? replacement))
            {
                output.Add(replacement!.WithLeadingTrivia(visited.Statements[i].GetLeadingTrivia()).WithTrailingTrivia(visited.Statements[i + 1].GetTrailingTrivia()));
                i++; continue;
            }
            output.Add(visited.Statements[i]);
        }
        return visited.WithStatements(SyntaxFactory.List(output));
    }

    private bool TryMerge(StatementSyntax first, StatementSyntax second, out LocalDeclarationStatementSyntax? replacement)
    {
        replacement = null;
        if (!Safe(first) || !Safe(second) || !UncapturedSafeMethod(first) ||
            first is not LocalDeclarationStatementSyntax { Modifiers.Count: 0, UsingKeyword.RawKind: 0, Declaration.Variables.Count: 1 } declaration ||
            declaration.Declaration.Variables[0] is not { Initializer.Value: ObjectCreationExpressionSyntax creation } variable ||
            creation.Initializer is not null || creation.ArgumentList is not { Arguments.Count: 0 } ||
            model.GetDeclaredSymbol(variable) is not ILocalSymbol { RefKind: RefKind.None } local ||
            model.GetTypeInfo(creation).Type is not INamedTypeSymbol type || !SymbolEqualityComparer.IncludeNullability.Equals(local.Type, type) ||
            model.GetSymbolInfo(creation).Symbol is not IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters.Length: 0 } ||
            second is not ExpressionStatementSyntax expressionStatement)
        {
            return false;
        }

        ExpressionSyntax? item = null;
        SyntaxKind kind = default;
        if (options.PreferIntegerFieldObjectInitializer &&
            expressionStatement.Expression is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver, Name: IdentifierNameSyntax fieldName } access, Right: LiteralExpressionSyntax value } &&
            SymbolEqualityComparer.Default.Equals(local, model.GetSymbolInfo(receiver).Symbol) &&
            model.GetSymbolInfo(access).Symbol is IFieldSymbol { IsStatic: false, IsReadOnly: false, IsVolatile: false, Type.SpecialType: SpecialType.System_Int32 } &&
            model.GetConstantValue(value) is { HasValue: true, Value: int })
        {
            kind = SyntaxKind.ObjectInitializerExpression;
            item = SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, fieldName.WithoutTrivia(), value.WithoutTrivia());
        }
        else if (options.PreferListIntegerCollectionInitializer && type.MetadataName == "List`1" && type.ContainingNamespace.ToDisplayString() == "System.Collections.Generic" &&
            type.TypeArguments.Length == 1 && type.TypeArguments[0].SpecialType == SpecialType.System_Int32 &&
            expressionStatement.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax listReceiver, Name.Identifier.ValueText: "Add" }, ArgumentList.Arguments.Count: 1 } invocation &&
            invocation.ArgumentList.Arguments[0] is { RefKindKeyword.RawKind: 0, NameColon: null, Expression: LiteralExpressionSyntax listValue } &&
            SymbolEqualityComparer.Default.Equals(local, model.GetSymbolInfo(listReceiver).Symbol) && model.GetConstantValue(listValue) is { HasValue: true, Value: int } &&
            model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "Add", IsStatic: false, Parameters.Length: 1, ReturnsVoid: true } method &&
            SymbolEqualityComparer.Default.Equals(method.ContainingType, type) && method.Parameters[0].Type.SpecialType == SpecialType.System_Int32)
        {
            kind = SyntaxKind.CollectionInitializerExpression;
            item = listValue.WithoutTrivia();
        }
        if (item is null)
        {
            return false;
        }

        var initialized = creation.WithInitializer(SyntaxFactory.InitializerExpression(kind, SyntaxFactory.SingletonSeparatedList(item)));
        replacement = declaration.ReplaceNode(creation, initialized);
        return true;
    }

    private static bool UncapturedSafeMethod(SyntaxNode n)
    {
        return n.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Body: { } body } method &&
        !method.Modifiers.Any(SyntaxKind.UnsafeKeyword) && !body.DescendantNodes().Any(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or UnsafeStatementSyntax);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Concat(n.GetLeadingTrivia()).Concat(n.GetTrailingTrivia())
            .Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
