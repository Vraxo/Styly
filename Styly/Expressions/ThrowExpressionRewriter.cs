using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Expressions;

/// <summary>Folds an if-throw followed by a literal return into a throw expression.</summary>
internal sealed class ThrowExpressionRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        BlockSyntax visited = (BlockSyntax)base.VisitBlock(node)!;
        var statements = visited.Statements;
        for (int i = 0; i + 1 < statements.Count; i++)
        {
            if (statements[i] is not IfStatementSyntax { Condition: IdentifierNameSyntax condition, Else: null, Statement: ThrowStatementSyntax { Expression: ObjectCreationExpressionSyntax thrown } } statement ||
                statements[i + 1] is not ReturnStatementSyntax { Expression: LiteralExpressionSyntax literal } result || !Safe(statement) || !Safe(result))
            {
                continue;
            }

            ConditionalExpressionSyntax conditional = SyntaxFactory.ConditionalExpression(condition.WithoutTrivia(),
                SyntaxFactory.ThrowExpression(thrown.WithoutTrivia()), literal.WithoutTrivia());
            var replacement = SyntaxFactory.ReturnStatement(conditional).WithLeadingTrivia(statement.GetLeadingTrivia()).WithTrailingTrivia(result.GetTrailingTrivia());
            statements = statements.Replace(statement, replacement).RemoveAt(i + 1);
        }
        return visited.WithStatements(statements);
    }
    private static bool Safe(SyntaxNode n)
    {
        return !n.ContainsDirectives && !n.DescendantTrivia().Concat(n.GetLeadingTrivia()).Concat(n.GetTrailingTrivia()).Any(t =>
        !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
