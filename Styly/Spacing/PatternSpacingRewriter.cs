using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Spacing;

// NormalizeWhitespace can leave these token boundaries unlike the SDK formatter.
// Only correct whitespace-only gaps; comments and line breaks are left untouched.
internal sealed class PatternSpacingRewriter : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitIsPatternExpression(IsPatternExpressionSyntax node)
    {
        var visited = (IsPatternExpressionSyntax)base.VisitIsPatternExpression(node)!;
        SyntaxToken previous = visited.Expression.GetLastToken();
        if (!previous.TrailingTrivia.Any() && !visited.IsKeyword.LeadingTrivia.Any())
            visited = visited.WithIsKeyword(visited.IsKeyword.WithLeadingTrivia(SyntaxFactory.Space));
        return visited;
    }

    public override SyntaxNode? VisitCatchClause(CatchClauseSyntax node)
    {
        var visited = (CatchClauseSyntax)base.VisitCatchClause(node)!;
        if (visited.Declaration is { } declaration && visited.Filter is { } filter &&
            !declaration.CloseParenToken.TrailingTrivia.Any() && !filter.WhenKeyword.LeadingTrivia.Any())
            visited = visited.WithFilter(filter.WithWhenKeyword(filter.WhenKeyword.WithLeadingTrivia(SyntaxFactory.Space)));
        return visited;
    }

    public override SyntaxNode? VisitDeclarationExpression(DeclarationExpressionSyntax node)
    {
        var visited = (DeclarationExpressionSyntax)base.VisitDeclarationExpression(node)!;
        if (visited.Type is IdentifierNameSyntax { Identifier.ValueText: "var" } type &&
            visited.Designation is ParenthesizedVariableDesignationSyntax designation &&
            !type.GetTrailingTrivia().Any() && !designation.GetLeadingTrivia().Any())
            visited = visited.WithType(type.WithTrailingTrivia(SyntaxFactory.Space));
        return visited;
    }

    public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node)
    {
        var visited = (CastExpressionSyntax)base.VisitCastExpression(node)!;
        if (visited.Type is not NullableTypeSyntax nullable)
            return visited;
        SyntaxToken question = nullable.QuestionToken;
        SyntaxToken close = visited.CloseParenToken;
        if (question.TrailingTrivia.All(t => t.IsKind(SyntaxKind.WhitespaceTrivia)) &&
            close.LeadingTrivia.All(t => t.IsKind(SyntaxKind.WhitespaceTrivia)))
        {
            visited = visited.WithType(nullable.WithQuestionToken(question.WithTrailingTrivia(default(SyntaxTriviaList))))
                .WithCloseParenToken(close.WithLeadingTrivia(default(SyntaxTriviaList)));
        }
        return visited;
    }
}
