using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Styly.Core;

/// <summary>
/// Lays a parameter list out one parameter per line, indented one level under its owner.
/// Shared by record primary constructors and method-like declarations.
/// </summary>
internal static class ParameterListLayout
{
    /// <summary>True when the list can be re-laid out without moving comments, directives, or unusual separators.</summary>
    public static bool CanReflow(ParameterListSyntax list) =>
        list.Parameters.Count > 0 &&
        list.Parameters.SeparatorCount == list.Parameters.Count - 1 &&
        !list.DescendantTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) &&
                                          !t.IsKind(SyntaxKind.EndOfLineTrivia));

    public static ParameterListSyntax Reflow(ParameterListSyntax list, SyntaxNode owner)
    {
        SyntaxTrivia indentation = owner.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
        string indent = (indentation.IsKind(SyntaxKind.None) ? "" : indentation.ToString()) + "    ";
        SyntaxTrivia newline = SyntaxFactory.LineFeed;
        ParameterSyntax[] parameters = list.Parameters.Select(parameter => parameter
            .WithoutLeadingTrivia().WithoutTrailingTrivia()
            .WithLeadingTrivia(SyntaxFactory.Whitespace(indent))).ToArray();
        SyntaxToken[] separators = list.Parameters.GetSeparators()
            .Select(token => token.WithoutTrivia().WithTrailingTrivia(newline)).ToArray();
        return list
            .WithOpenParenToken(list.OpenParenToken.WithTrailingTrivia(newline))
            .WithParameters(SyntaxFactory.SeparatedList(parameters, separators))
            .WithCloseParenToken(list.CloseParenToken.WithLeadingTrivia());
    }
}
