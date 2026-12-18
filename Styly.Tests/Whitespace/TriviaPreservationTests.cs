using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Whitespace;

public class TriviaPreservationTests
{
    [Fact]
    public void TriviaPreservation_PreservesSelectedBlankGapsAndIsIdempotent()
    {
        const string source = "class C { C() :\n\nthis(1) {} C(int x) {} int M(bool b) =>\n\nb ?\n\n1 :\n\n2; void N(bool b) { if (b) { M(b); }\n\nM(b); if (b) {\n\n}\n\n} }";
        FormatOptions o = new();
        o.Whitespace.Preservation.AfterConditionalTokens = true;
        o.Whitespace.Preservation.AfterArrow = true;
        o.Whitespace.Preservation.AfterConstructorColon = true;
        o.Whitespace.Preservation.BetweenClosingBraces = true;
        o.Whitespace.Preservation.AfterBlockStatements = true;
        string result = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(result).GetRoot();
        var condition = root.DescendantNodes().OfType<ConditionalExpressionSyntax>().Single();
        Assert.True(GapAfter(condition.QuestionToken) >= 2);
        Assert.True(GapAfter(condition.ColonToken) >= 2);
        Assert.True(GapAfter(root.DescendantNodes().OfType<ArrowExpressionClauseSyntax>().Single().ArrowToken) >= 2);
        Assert.True(GapAfter(root.DescendantNodes().OfType<ConstructorInitializerSyntax>().Single().ColonToken) >= 2);
        var blocks = root.DescendantNodes().OfType<BlockSyntax>().ToArray();
        Assert.Contains(blocks, b => b.Parent is IfStatementSyntax && GapAfter(b.CloseBraceToken) >= 2);
        Assert.Contains(blocks, b => b.CloseBraceToken.GetNextToken().IsKind(SyntaxKind.CloseBraceToken) && GapAfter(b.CloseBraceToken) >= 2);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void TriviaPreservation_PreservesMultipleBlankLinesButDoesNotMoveComments()
    {
        const string source = "class C { void M() { int a = 1;\n\n\n\nint b = 2;\n\n// keep\nM(); } }";
        FormatOptions o = new(); o.Whitespace.Preservation.MultipleBlankLines = true;
        string result = CodeFormatter.Reformat(source, o);
        var first = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<LocalDeclarationStatementSyntax>().First();
        Assert.True(GapAfter(first.GetLastToken()) >= 4);
        Assert.Contains("// keep", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void TriviaPreservation_PreservesOriginallyInlineIfInvocationOnly()
    {
        const string source = "class C { void M(bool b) { if (b) M(b); if (b)\nM(b); } }";
        FormatOptions o = new(); o.Whitespace.Preservation.InlineIfInvocation = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<IfStatementSyntax>().ToArray();
        Assert.Equal(0, GapAfter(nodes[0].CloseParenToken));
        Assert.True(GapAfter(nodes[1].CloseParenToken) >= 1);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void TriviaPreservation_KeepsOriginallyAdjacentStatementAfterBlock()
    {
        const string source = "class C { void M(bool b) { if (b) { M(b); }\nM(b); } }";
        FormatOptions o = new();
        o.Spacing.EmptyLineAfterControlFlow = true;
        o.Whitespace.Preservation.AdjacentStatementAfterBlock = true;
        string result = CodeFormatter.Reformat(source, o);
        var statement = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<IfStatementSyntax>().Single();
        Assert.Equal(1, GapAfter(statement.GetLastToken()));
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void TriviaPreservation_SettingsAreOptInAndConfigurable()
    {
        string serializedDefaults = ConfigurationToml.SerializeDefault();
        Assert.Contains("[format.whitespace.preservation]", serializedDefaults);
        Assert.Contains("after_arrow = false", serializedDefaults);
        Assert.DoesNotContain("preserve_blank_lines_", serializedDefaults);
        var defaults = ConfigurationToml.Deserialize(serializedDefaults);
        Assert.False(defaults.Format.Whitespace.Preservation.HasAny());

        var config = ConfigurationToml.Deserialize(
            "[format.whitespace.preservation]\n" +
            "after_conditional_tokens = true\n" +
            "after_arrow = true\n" +
            "after_constructor_colon = true\n" +
            "between_closing_braces = true\n" +
            "after_block_statements = true\n" +
            "adjacent_statement_after_block = true\n" +
            "multiple_blank_lines = true\n" +
            "inline_if_invocation = true");
        var preservation = config.Format.Whitespace.Preservation;
        Assert.True(preservation.AfterConditionalTokens);
        Assert.True(preservation.AfterArrow);
        Assert.True(preservation.AfterConstructorColon);
        Assert.True(preservation.BetweenClosingBraces);
        Assert.True(preservation.AfterBlockStatements);
        Assert.True(preservation.AdjacentStatementAfterBlock);
        Assert.True(preservation.MultipleBlankLines);
        Assert.True(preservation.InlineIfInvocation);
        Assert.Equal(4, config.Format.Whitespace.IndentSize);
    }

    private static int GapAfter(SyntaxToken token) => token.TrailingTrivia.Concat(token.GetNextToken().LeadingTrivia).Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
}
