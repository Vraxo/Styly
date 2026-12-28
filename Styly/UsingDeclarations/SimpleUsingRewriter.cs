using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.UsingDeclarations;

/// <summary>Converts empty using blocks only when disposal still occurs at block end.</summary>
internal sealed class SimpleUsingRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        BlockSyntax visited = (BlockSyntax)base.VisitBlock(node)!;
        if (visited.Statements.LastOrDefault() is not UsingStatementSyntax { Declaration: { } declaration, Statement: BlockSyntax { Statements.Count: 0 } } statement ||
            statement.AwaitKeyword != default || statement.ContainsDirectives || statement.DescendantTrivia().Any(t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return visited;
        }
        // Widening the variable's scope must not collide with or rebind names in
        // the surrounding block (including earlier nested blocks/local functions).
        var names = declaration.Variables.Select(v => v.Identifier.ValueText).ToHashSet(StringComparer.Ordinal);
        if (visited.Statements.Take(visited.Statements.Count - 1).SelectMany(s => s.DescendantTokens())
            .Any(t => t.IsKind(SyntaxKind.IdentifierToken) && names.Contains(t.ValueText)))
        {
            return visited;
        }

        LocalDeclarationStatementSyntax replacement = SyntaxFactory.LocalDeclarationStatement(declaration)
            .WithUsingKeyword(SyntaxFactory.Token(SyntaxKind.UsingKeyword)).WithTriviaFrom(statement);
        return visited.WithStatements(visited.Statements.Replace(statement, replacement));
    }
}
