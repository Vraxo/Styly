using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Core;

namespace Styly.RecordParameters;

internal sealed class RecordParameterRewriter(RecordParameterOptions options) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        RecordDeclarationSyntax visited = (RecordDeclarationSyntax)base.VisitRecordDeclaration(node)!;
        ParameterListSyntax? list = visited.ParameterList;
        if (list is null || list.Parameters.Count == 0 ||
            list.Parameters.SeparatorCount != list.Parameters.Count - 1 ||
            list.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) &&
                                             !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            // Do not move comments, directives, or unusual trailing separators.
            return visited;
        }

        bool multiline = options.Style == RecordParameterStyle.MultiLine ||
            (options.Style == RecordParameterStyle.Preserve &&
             list.HasAnnotations(LayoutAnnotator.MultiLineRecordParametersAnnotationKind));
        if (!multiline)
        {
            // NormalizeWhitespace has already made uncomplicated lists single-line.
            return visited;
        }

        SyntaxTrivia indentation = node.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
        string indent = (indentation.IsKind(SyntaxKind.None) ? "" : indentation.ToString()) + "    ";
        SyntaxTrivia newline = SyntaxFactory.LineFeed;
        ParameterSyntax[] parameters = list.Parameters.Select(parameter => parameter
            .WithoutLeadingTrivia().WithoutTrailingTrivia()
            .WithLeadingTrivia(SyntaxFactory.Whitespace(indent))).ToArray();
        SyntaxToken[] separators = list.Parameters.GetSeparators()
            .Select(token => token.WithoutTrivia().WithTrailingTrivia(newline)).ToArray();
        ParameterListSyntax formatted = list
            .WithOpenParenToken(list.OpenParenToken.WithTrailingTrivia(newline))
            .WithParameters(SyntaxFactory.SeparatedList(parameters, separators))
            .WithCloseParenToken(list.CloseParenToken.WithLeadingTrivia());
        return visited.WithParameterList(formatted);
    }
}
