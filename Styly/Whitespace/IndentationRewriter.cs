using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Styly.Whitespace;

/// <summary>Maps formatter-generated four-space indentation to an opt-in size/style.</summary>
internal sealed class IndentationRewriter(WhitespaceOptions options) : CSharpSyntaxRewriter
{
    private bool _atLineStart = true;

    public static void Validate(WhitespaceOptions options)
    {
        if (options.IndentSize is < 1 or > 16 || options.TabWidth is < 1 or > 16 || !Enum.IsDefined(options.IndentStyle))
        {
            throw new InvalidDataException("format.whitespace.indent_size and tab_width must be between 1 and 16, and indent_style must be spaces or tabs.");
        }
    }

    public static SyntaxNode Apply(SyntaxNode root, WhitespaceOptions options)
    {
        if (options.IndentSize == 4 && options.TabWidth == 4 && options.IndentStyle == IndentationMode.Spaces)
        {
            return root;
        }
        // Directives, documentation comments and multi-line text need lexical
        // context that this indentation-only pass deliberately does not alter.
        if (root.ContainsDirectives || root.DescendantTrivia().Any(t => t.HasStructure || t.IsKind(SyntaxKind.MultiLineCommentTrivia)) ||
            root.DescendantTokens().Any(t => t.Text.Contains('\n') || t.Text.Contains('\r')))
        {
            throw new InvalidOperationException("Custom indentation is not supported in files containing directives, structured trivia, multi-line comments, or multi-line tokens.");
        }

        return new IndentationRewriter(options).Visit(root);
    }

    public override SyntaxToken VisitToken(SyntaxToken token)
    {
        var leading = RewriteTrivia(token.LeadingTrivia);
        if (token.Text.Length > 0)
        {
            _atLineStart = false;
        }

        var trailing = RewriteTrivia(token.TrailingTrivia);
        return token.WithLeadingTrivia(leading).WithTrailingTrivia(trailing);
    }

    private SyntaxTriviaList RewriteTrivia(SyntaxTriviaList input)
    {
        var output = new List<SyntaxTrivia>();
        foreach (SyntaxTrivia trivia in input)
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                output.Add(trivia);
                _atLineStart = true;
            }
            else if (_atLineStart && trivia.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                int columns = 0;
                foreach (char c in trivia.ToFullString())
                {
                    columns = c == '\t' ? columns + options.TabWidth - columns % options.TabWidth : columns + 1;
                }

                int target = columns / 4 * options.IndentSize + columns % 4;
                string indent = options.IndentStyle == IndentationMode.Tabs
                    ? new string('\t', target / options.TabWidth) + new string(' ', target % options.TabWidth)
                    : new string(' ', target);
                if (indent.Length > 0)
                {
                    output.Add(SyntaxFactory.Whitespace(indent));
                }
            }
            else
            {
                output.Add(trivia);
                if (!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
                {
                    _atLineStart = false;
                }
            }
        }
        return SyntaxFactory.TriviaList(output);
    }
}
