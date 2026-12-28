using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Whitespace;

/// <summary>Preserves selected existing whitespace-only gaps without moving comments.</summary>
internal static class TriviaPreservation
{
    private const string Blank = "Styly.PreserveBlankGap";
    private const string Adjacent = "Styly.PreserveAdjacentBlockStatement";
    private const string InlineStart = "Styly.PreserveInlineStart";
    private const string InlineEnd = "Styly.PreserveInlineEnd";

    public static SyntaxNode Capture(SyntaxNode root, WhitespacePreservationOptions options)
    {
        var annotations = new Dictionary<SyntaxToken, List<SyntaxAnnotation>>();
        var tokens = root.DescendantTokens().ToArray();
        for (int i = 1; i < tokens.Length; i++)
        {
            SyntaxToken previous = tokens[i - 1], current = tokens[i];
            if (current.IsKind(SyntaxKind.EndOfFileToken))
            {
                continue;
            }

            var gap = previous.TrailingTrivia.Concat(current.LeadingTrivia).ToArray();
            if (!gap.All(IsWhitespace))
            {
                continue;
            }

            int lines = gap.Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
            bool conditional = options.AfterConditionalTokens && previous.Parent is ConditionalExpressionSyntax conditionalExpression &&
                (previous == conditionalExpression.QuestionToken || previous == conditionalExpression.ColonToken);
            bool arrow = options.AfterArrow && previous.Parent is ArrowExpressionClauseSyntax arrowExpression && previous == arrowExpression.ArrowToken;
            bool colon = options.AfterConstructorColon && previous.Parent is ConstructorInitializerSyntax initializer && previous == initializer.ColonToken;
            bool braces = options.BetweenClosingBraces && previous.IsKind(SyntaxKind.CloseBraceToken) && current.IsKind(SyntaxKind.CloseBraceToken);
            bool statement = options.AfterBlockStatements && IsFollowingBlockStatement(previous, current);
            if (lines >= 2 && (conditional || arrow || colon || braces || statement || (options.MultipleBlankLines && lines >= 3)))
            {
                Add(annotations, current, new SyntaxAnnotation(Blank, lines.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }

            if (lines == 1 && options.AdjacentStatementAfterBlock && IsFollowingBlockStatement(previous, current))
            {
                Add(annotations, current, new SyntaxAnnotation(Adjacent));
            }

            if (lines == 0 && options.InlineIfInvocation && IsInlineIfInvocation(previous, current))
            {
                Add(annotations, previous, new SyntaxAnnotation(InlineEnd));
                Add(annotations, current, new SyntaxAnnotation(InlineStart));
            }
        }
        return root.ReplaceTokens(annotations.Keys, (original, rewritten) => rewritten.WithAdditionalAnnotations([.. annotations[original]]));
    }

    public static SyntaxNode Restore(SyntaxNode root, LineEndingStyle lineEndings)
    {
        SyntaxToken[] tokens = [.. root.DescendantTokens()];
        var replacements = new Dictionary<SyntaxToken, SyntaxToken>();
        for (int i = 1; i < tokens.Length; i++)
        {
            SyntaxToken previous = tokens[i - 1], current = tokens[i];
            var gap = previous.TrailingTrivia.Concat(current.LeadingTrivia).ToArray();
            if (!gap.All(IsWhitespace))
            {
                continue;
            }

            if (current.HasAnnotations(InlineStart) && previous.HasAnnotations(InlineEnd) && IsInlineIfInvocation(previous, current))
            {
                replacements[previous] = previous.WithTrailingTrivia(SyntaxFactory.Space);
                replacements[current] = current.WithLeadingTrivia(default(SyntaxTriviaList));
                continue;
            }
            if (current.HasAnnotations(Adjacent) && IsFollowingBlockStatement(previous, current) &&
                gap.Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia)) > 1)
            {
                string eol = lineEndings == LineEndingStyle.Crlf ? "\r\n" : lineEndings == LineEndingStyle.Lf ? "\n" :
                    gap.FirstOrDefault(t => t.IsKind(SyntaxKind.EndOfLineTrivia)).ToFullString();
                SyntaxTrivia indentation = current.LeadingTrivia.LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
                replacements[previous] = previous.WithTrailingTrivia(SyntaxFactory.EndOfLine(eol));
                replacements[current] = current.WithLeadingTrivia(indentation.IsKind(SyntaxKind.WhitespaceTrivia)
                    ? SyntaxFactory.TriviaList(indentation) : default);
                continue;
            }
            SyntaxAnnotation? mark = current.GetAnnotations(Blank).FirstOrDefault();
            if (mark?.Data is null || !int.TryParse(mark.Data, out int wanted))
            {
                continue;
            }

            int existing = gap.Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
            int missing = Math.Max(0, wanted - existing);
            if (missing == 0)
            {
                continue;
            }

            string newline = lineEndings == LineEndingStyle.Crlf ? "\r\n" : lineEndings == LineEndingStyle.Lf ? "\n" :
                gap.FirstOrDefault(t => t.IsKind(SyntaxKind.EndOfLineTrivia)).ToFullString() switch { "\r\n" => "\r\n", _ => "\n" };
            replacements[current] = current.WithLeadingTrivia(current.LeadingTrivia.InsertRange(0, Enumerable.Repeat(SyntaxFactory.EndOfLine(newline), missing)));
        }
        return root.ReplaceTokens(replacements.Keys, (original, _) => replacements[original]);
    }

    private static bool IsWhitespace(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);
    }

    private static void Add(Dictionary<SyntaxToken, List<SyntaxAnnotation>> map, SyntaxToken token, SyntaxAnnotation annotation)
    {
        if (!map.TryGetValue(token, out var list))
        {
            map[token] = list = [];
        }

        list.Add(annotation);
    }

    private static bool IsInlineIfInvocation(SyntaxToken previous, SyntaxToken current)
    {
        return current.Parent?.AncestorsAndSelf().OfType<ExpressionStatementSyntax>().FirstOrDefault() is { Expression: InvocationExpressionSyntax } statement &&
        statement.GetFirstToken() == current && statement.Parent is IfStatementSyntax { Else: null } owner && owner.CloseParenToken == previous;
    }

    private static bool IsFollowingBlockStatement(SyntaxToken previous, SyntaxToken current)
    {
        if (!previous.IsKind(SyntaxKind.CloseBraceToken))
        {
            return false;
        }

        foreach (StatementSyntax statement in previous.Parent!.AncestorsAndSelf().OfType<StatementSyntax>())
        {
            if (statement.GetLastToken() != previous || statement.Parent is not BlockSyntax container)
            {
                continue;
            }

            int index = container.Statements.IndexOf(statement);
            if (index >= 0 && index + 1 < container.Statements.Count && container.Statements[index + 1].GetFirstToken() == current)
            {
                return true;
            }
        }
        return false;
    }
}
