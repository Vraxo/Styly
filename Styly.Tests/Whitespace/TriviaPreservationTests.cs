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
        (GapAfter(condition.QuestionToken) >= 2).Should().BeTrue();
        (GapAfter(condition.ColonToken) >= 2).Should().BeTrue();
        (GapAfter(root.DescendantNodes().OfType<ArrowExpressionClauseSyntax>().Single().ArrowToken) >= 2).Should().BeTrue();
        (GapAfter(root.DescendantNodes().OfType<ConstructorInitializerSyntax>().Single().ColonToken) >= 2).Should().BeTrue();
        var blocks = root.DescendantNodes().OfType<BlockSyntax>().ToArray();
        blocks.Should().Contain(b => b.Parent is IfStatementSyntax && GapAfter(b.CloseBraceToken) >= 2);
        blocks.Should().Contain(b => b.CloseBraceToken.GetNextToken().IsKind(SyntaxKind.CloseBraceToken) && GapAfter(b.CloseBraceToken) >= 2);
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void TriviaPreservation_PreservesMultipleBlankLinesButDoesNotMoveComments()
    {
        const string source = "class C { void M() { int a = 1;\n\n\n\nint b = 2;\n\n// keep\nM(); } }";
        FormatOptions o = new(); o.Whitespace.Preservation.MultipleBlankLines = true;
        string result = CodeFormatter.Reformat(source, o);
        var first = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<LocalDeclarationStatementSyntax>().First();
        (GapAfter(first.GetLastToken()) >= 4).Should().BeTrue();
        result.Should().Contain("// keep");
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void TriviaPreservation_PreservesOriginallyInlineIfInvocationOnly()
    {
        const string source = "class C { void M(bool b) { if (b) M(b); if (b)\nM(b); } }";
        FormatOptions o = new(); o.Whitespace.Preservation.InlineIfInvocation = true;
        string result = CodeFormatter.Reformat(source, o);
        var nodes = CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<IfStatementSyntax>().ToArray();
        GapAfter(nodes[0].CloseParenToken).Should().Be(0);
        (GapAfter(nodes[1].CloseParenToken) >= 1).Should().BeTrue();
        CodeFormatter.Reformat(result, o).Should().Be(result);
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
        GapAfter(statement.GetLastToken()).Should().Be(1);
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void TriviaPreservation_SettingsAreOptInAndConfigurable()
    {
        string serializedDefaults = ConfigurationToml.SerializeDefault();
        serializedDefaults.Should().Contain("[format.whitespace.preservation]");
        serializedDefaults.Should().Contain("after_arrow = false");
        serializedDefaults.Should().NotContain("preserve_blank_lines_");
        var defaults = ConfigurationToml.Deserialize(serializedDefaults);
        defaults.Format.Whitespace.Preservation.HasAny().Should().BeFalse();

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
        preservation.AfterConditionalTokens.Should().BeTrue();
        preservation.AfterArrow.Should().BeTrue();
        preservation.AfterConstructorColon.Should().BeTrue();
        preservation.BetweenClosingBraces.Should().BeTrue();
        preservation.AfterBlockStatements.Should().BeTrue();
        preservation.AdjacentStatementAfterBlock.Should().BeTrue();
        preservation.MultipleBlankLines.Should().BeTrue();
        preservation.InlineIfInvocation.Should().BeTrue();
        config.Format.Whitespace.IndentSize.Should().Be(4);
    }

    private static int GapAfter(SyntaxToken token)
    {
        return token.TrailingTrivia.Concat(token.GetNextToken().LeadingTrivia).Count(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
