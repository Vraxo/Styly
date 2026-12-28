using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Modifier;

/// <summary>Small, opt-in subsets that avoid partial types, comments and unresolved writes.</summary>
internal sealed class ConservativeModifierRewriter(ModifiersOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        return AddInternal((ClassDeclarationSyntax)base.VisitClassDeclaration(node)!, node.Parent);
    }

    public override SyntaxNode? VisitInterfaceDeclaration(InterfaceDeclarationSyntax node)
    {
        return AddInternal((InterfaceDeclarationSyntax)base.VisitInterfaceDeclaration(node)!, node.Parent);
    }

    public override SyntaxNode? VisitStructDeclaration(StructDeclarationSyntax node)
    {
        var visited = (StructDeclarationSyntax)base.VisitStructDeclaration(node)!;
        if (options.PreferReadonlyEmptyStructs && visited.Members.Count == 0 && visited.AttributeLists.Count == 0 &&
            visited.BaseList is null && !visited.Modifiers.Any(t => t.IsKind(SyntaxKind.ReadOnlyKeyword) || t.IsKind(SyntaxKind.PartialKeyword) || t.IsKind(SyntaxKind.RefKeyword)) && Safe(visited))
        {
            visited = visited.AddModifiers(SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword));
        }

        return AddInternal(visited, node.Parent);
    }
    public override SyntaxNode? VisitEnumDeclaration(EnumDeclarationSyntax node)
    {
        return AddInternal((EnumDeclarationSyntax)base.VisitEnumDeclaration(node)!, node.Parent);
    }

    private T AddInternal<T>(T node, SyntaxNode? parent) where T : MemberDeclarationSyntax
    {
        if (!options.AddInternalToTopLevelTypes || parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax) || !Safe(node))
        {
            return node;
        }

        SyntaxTokenList modifiers = node switch { BaseTypeDeclarationSyntax d => d.Modifiers, _ => default };
        if (modifiers.Any(t => t.IsKind(SyntaxKind.PublicKeyword) || t.IsKind(SyntaxKind.InternalKeyword) || t.IsKind(SyntaxKind.FileKeyword) || t.IsKind(SyntaxKind.PartialKeyword)))
        {
            return node;
        }

        SyntaxTokenList changed = modifiers.Insert(0, SyntaxFactory.Token(SyntaxKind.InternalKeyword));
        return (T)(MemberDeclarationSyntax)(node switch
        {
            ClassDeclarationSyntax d => d.WithModifiers(changed),
            StructDeclarationSyntax d => d.WithModifiers(changed),
            InterfaceDeclarationSyntax d => d.WithModifiers(changed),
            EnumDeclarationSyntax d => d.WithModifiers(changed),
            _ => node
        });
    }

    public override SyntaxNode? VisitFieldDeclaration(FieldDeclarationSyntax node)
    {
        if (!options.PreferReadonlyUnusedPrivateFields || node.Parent is not TypeDeclarationSyntax type || type.Modifiers.Any(SyntaxKind.PartialKeyword) ||
            !node.Modifiers.Any(SyntaxKind.PrivateKeyword) || node.Modifiers.Any(t => t.IsKind(SyntaxKind.ReadOnlyKeyword) || t.IsKind(SyntaxKind.ConstKeyword) || t.IsKind(SyntaxKind.VolatileKeyword)) ||
            node.AttributeLists.Count != 0 || node.Declaration.Type is not PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.IntKeyword } ||
            node.Declaration.Variables.Count != 1 || node.Declaration.Variables[0].Initializer?.Value is not LiteralExpressionSyntax literal ||
            !literal.IsKind(SyntaxKind.NumericLiteralExpression) || !Safe(node))
        {
            return base.VisitFieldDeclaration(node);
        }

        string name = node.Declaration.Variables[0].Identifier.ValueText;
        if (type.DescendantTokens().Count(t => t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == name) != 1)
        {
            return base.VisitFieldDeclaration(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword)).WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        if (!options.PreferReadonlyLiteralStructMembers || node.Parent is not StructDeclarationSyntax parent ||
            parent.Modifiers.Any(SyntaxKind.ReadOnlyKeyword) || node.Modifiers.Count != 0 || node.AttributeLists.Count != 0 ||
            node.ParameterList.Parameters.Count != 0 || node.TypeParameterList is not null || node.ReturnType is not PredefinedTypeSyntax ||
            node.ExpressionBody?.Expression is not LiteralExpressionSyntax || !Safe(node))
        {
            return base.VisitMethodDeclaration(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword)).WithTriviaFrom(node);
    }

    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Any(t =>
        !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
