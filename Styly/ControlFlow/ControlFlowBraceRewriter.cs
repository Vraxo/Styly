using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.ControlFlow;

/// <summary>Adds braces around safe embedded statements without removing existing braces.</summary>
internal sealed class ControlFlowBraceRewriter : CSharpSyntaxRewriter
{
    private static StatementSyntax AddBraces(StatementSyntax statement, SyntaxNode owner)
    {
        // Leave comments, directives and empty statements where they were; moving
        // trivia or changing an intentional empty loop needs user intent.
        if (statement is BlockSyntax or EmptyStatementSyntax or LabeledStatementSyntax ||
            owner.ContainsDirectives || owner.GetLeadingTrivia().Concat(owner.GetTrailingTrivia())
                .Concat(owner.DescendantTrivia()).Any(t =>
                    !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return statement;
        }

        return SyntaxFactory.Block(statement.WithoutLeadingTrivia())
            .WithLeadingTrivia(statement.GetLeadingTrivia());
    }

    public override SyntaxNode? VisitIfStatement(IfStatementSyntax node)
    {
        IfStatementSyntax visited = (IfStatementSyntax)base.VisitIfStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitElseClause(ElseClauseSyntax node)
    {
        ElseClauseSyntax visited = (ElseClauseSyntax)base.VisitElseClause(node)!;
        // Keep else-if chains intact; their if bodies are visited separately.
        return visited.Statement is IfStatementSyntax ? visited : visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitForStatement(ForStatementSyntax node)
    {
        ForStatementSyntax visited = (ForStatementSyntax)base.VisitForStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax node)
    {
        ForEachStatementSyntax visited = (ForEachStatementSyntax)base.VisitForEachStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
    {
        ForEachVariableStatementSyntax visited = (ForEachVariableStatementSyntax)base.VisitForEachVariableStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax node)
    {
        WhileStatementSyntax visited = (WhileStatementSyntax)base.VisitWhileStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitDoStatement(DoStatementSyntax node)
    {
        DoStatementSyntax visited = (DoStatementSyntax)base.VisitDoStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitUsingStatement(UsingStatementSyntax node)
    {
        UsingStatementSyntax visited = (UsingStatementSyntax)base.VisitUsingStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }

    public override SyntaxNode? VisitLockStatement(LockStatementSyntax node)
    {
        LockStatementSyntax visited = (LockStatementSyntax)base.VisitLockStatement(node)!;
        return visited.WithStatement(AddBraces(visited.Statement, node));
    }
}
