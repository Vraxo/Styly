using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Modifier;

/// <summary>A deliberately small, semantic subset of readonly-field conversion.</summary>
internal sealed class PrivateReadonlyFieldRewriter(SemanticModel model) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitFieldDeclaration(FieldDeclarationSyntax node)
    {
        if (node.Parent is not ClassDeclarationSyntax type ||
            type.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax) ||
            type.Modifiers.Any(SyntaxKind.PartialKeyword) || type.AttributeLists.Count != 0 ||
            node.Modifiers.Count != 1 || !node.Modifiers[0].IsKind(SyntaxKind.PrivateKeyword) ||
            node.AttributeLists.Count != 0 || node.Declaration.Type is not PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.IntKeyword } ||
            node.Declaration.Variables.Count != 1 ||
            node.Declaration.Variables[0].Initializer?.Value is not LiteralExpressionSyntax literal ||
            !literal.IsKind(SyntaxKind.NumericLiteralExpression) ||
            node.SyntaxTree.GetRoot().DescendantTrivia(descendIntoTrivia: true).Any(t => t.IsDirective) ||
            node.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
            return base.VisitFieldDeclaration(node);

        if (model.GetDeclaredSymbol(node.Declaration.Variables[0]) is not IFieldSymbol field || field.Type.SpecialType != SpecialType.System_Int32)
            return base.VisitFieldDeclaration(node);

        // Only recognize plain reads in a few expression contexts. Assignments,
        // increment/decrement, ref/out, member accesses, and unknown uses all
        // block the rewrite. Nested types are included in this scan.
        foreach (IdentifierNameSyntax reference in type.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            SymbolInfo info = model.GetSymbolInfo(reference);
            if (reference.Identifier.ValueText == field.Name && info.Symbol is null)
                return base.VisitFieldDeclaration(node);
            if (!SymbolEqualityComparer.Default.Equals(info.Symbol, field)) continue;
            if (reference.Parent is not (ReturnStatementSyntax or ArrowExpressionClauseSyntax or EqualsValueClauseSyntax or BinaryExpressionSyntax))
                return base.VisitFieldDeclaration(node);
        }

        return node.AddModifiers(SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword).WithTrailingTrivia(SyntaxFactory.Space));
    }
}
