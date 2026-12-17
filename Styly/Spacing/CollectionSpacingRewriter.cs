using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Spacing;

// Optional single-line collection-expression spacing. Never move comments or
// change a boundary containing a line break.
internal sealed class CollectionSpacingRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitCollectionExpression(CollectionExpressionSyntax node)
    {
        var visited = (CollectionExpressionSyntax)base.VisitCollectionExpression(node)!;
        if (visited.Elements.Count == 0)
            return visited;

        var replacements = new Dictionary<SyntaxToken, SyntaxToken>();
        void Set(SyntaxToken original, Func<SyntaxToken, SyntaxToken> update)
        {
            replacements[original] = update(replacements.TryGetValue(original, out SyntaxToken current) ? current : original);
        }
        bool PlainGap(SyntaxToken left, SyntaxToken right) =>
            left.TrailingTrivia.All(t => t.IsKind(SyntaxKind.WhitespaceTrivia)) &&
            right.LeadingTrivia.All(t => t.IsKind(SyntaxKind.WhitespaceTrivia));

        SyntaxToken open = visited.OpenBracketToken;
        SyntaxToken first = visited.Elements[0].GetFirstToken();
        if (PlainGap(open, first))
        {
            Set(open, t => t.WithTrailingTrivia(default(SyntaxTriviaList)));
            Set(first, t => t.WithLeadingTrivia(default(SyntaxTriviaList)));
        }
        SyntaxToken last = visited.Elements[^1].GetLastToken();
        SyntaxToken close = visited.CloseBracketToken;
        if (PlainGap(last, close))
        {
            Set(last, t => t.WithTrailingTrivia(default(SyntaxTriviaList)));
            Set(close, t => t.WithLeadingTrivia(default(SyntaxTriviaList)));
        }
        foreach (SpreadElementSyntax spread in visited.Elements.OfType<SpreadElementSyntax>())
        {
            SyntaxToken dots = spread.OperatorToken;
            SyntaxToken value = spread.Expression.GetFirstToken();
            if (!PlainGap(dots, value)) continue;
            Set(dots, t => t.WithTrailingTrivia(SyntaxFactory.Space));
            Set(value, t => t.WithLeadingTrivia(default(SyntaxTriviaList)));
        }
        return replacements.Count == 0 ? visited : visited.ReplaceTokens(replacements.Keys, (original, _) => replacements[original]);
    }
}
