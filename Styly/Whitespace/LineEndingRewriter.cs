using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Styly.Whitespace;

/// <summary>Normalizes end-of-line trivia, not string tokens or multiline comment text.</summary>
internal sealed class LineEndingRewriter(string newline) : CSharpSyntaxRewriter(visitIntoStructuredTrivia: true)
{
    public override SyntaxTrivia VisitTrivia(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.EndOfLineTrivia)
            ? SyntaxFactory.EndOfLine(newline)
            : base.VisitTrivia(trivia);
    }
}
