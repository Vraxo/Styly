using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Spacing;

/// <summary>Outdents labels by one four-space level without moving comments.</summary>
internal sealed class LabelIndentRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitLabeledStatement(LabeledStatementSyntax node)
    {
        var visited = (LabeledStatementSyntax)base.VisitLabeledStatement(node)!;
        var trivia = visited.Identifier.LeadingTrivia;
        if (trivia.Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return visited;
        }

        int index = trivia.Count - 1;
        if (index < 0 || !trivia[index].IsKind(SyntaxKind.WhitespaceTrivia))
        {
            return visited;
        }

        string indentation = trivia[index].ToFullString();
        if (indentation.Length < 4 || !indentation.StartsWith("    ", StringComparison.Ordinal))
        {
            return visited;
        }

        var token = visited.Identifier.WithLeadingTrivia(trivia.Replace(trivia[index], SyntaxFactory.Whitespace(indentation[4..])));
        return visited.WithIdentifier(token);
    }
}
