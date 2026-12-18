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
        o.Whitespace.PreserveBlankLinesAfterConditionalTokens = true;
        o.Whitespace.PreserveBlankLinesAfterArrow = true;
        o.Whitespace.PreserveBlankLinesAfterConstructorColon = true;
        o.Whitespace.PreserveBlankLinesBetweenClosingBraces = true;
        o.Whitespace.PreserveBlankLinesAfterBlockStatements = true;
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
        FormatOptions o = new(); o.Whitespace.PreserveMultipleBlankLines = true;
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
        FormatOptions o = new(); o.Whitespace.PreserveInlineIfInvocation = true;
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
        o.Whitespace.PreserveAdjacentStatementAfterBlock = true;
        string result = CodeFormatter.Reformat(source, o);
        var statement = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<IfStatementSyntax>().Single();
        Assert.Equal(1, GapAfter(statement.GetLastToken()));
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void TriviaPreservation_SettingsAreOptInAndConfigurable()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Whitespace.PreserveMultipleBlankLines);
        var config = ConfigurationToml.Deserialize("[format.whitespace]\npreserve_blank_lines_after_arrow = true\npreserve_inline_if_invocation = true");
        Assert.True(config.Format.Whitespace.PreserveBlankLinesAfterArrow);
        Assert.True(config.Format.Whitespace.PreserveInlineIfInvocation);
    }

    private static int GapAfter(SyntaxToken token) => token.TrailingTrivia.Concat(token.GetNextToken().LeadingTrivia).Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
}
