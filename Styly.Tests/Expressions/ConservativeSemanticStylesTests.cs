using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Expressions;

public class ConservativeSemanticStylesTests
{
    [Fact]
    public void ConservativeSemanticStyles_DiscardsUnusedResultsAndUnreadLocalAssignmentsButNotShadowedDiscard()
    {
        const string source = "class C { int M() => 1; void A() { M(); int x; x = M(); } void B() { int _ = 0; M(); } void D() { int x; x = M(); System.Console.WriteLine(x); } void E() { M(); int _ = 0; } }";
        FormatOptions o = new(); o.Expressions.DiscardUnusedInvocationResults = true; o.Expressions.DiscardUnreadLocalAssignments = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        root.DescendantNodes().OfType<AssignmentExpressionSyntax>().Count(a => a.Left.ToString() == "_").Should().Be(2);
        text.Should().Contain("WriteLine(x)");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeSemanticStyles_NullConditionalAndIndexRequireUncapturedStringParameter()
    {
        const string source = "class C { int? Length(string s) { return s is null ? null : s.Length; } char Last(string s) { return s[s.Length - 1]; } int? Captured(string s) { System.Func<string> f = () => s; return s is null ? null : s.Length; } }";
        FormatOptions o = new(); o.Expressions.PreferNullConditionalForStringLength = true; o.Expressions.PreferIndexForLastStringCharacter = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("s?.Length");
        text.Should().Contain("s[^1]");
        text.Should().Contain("s is null ? null : s.Length");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeSemanticStyles_RangeConversionRequiresInBoundsLiteralAndSkipsExpressionTrees()
    {
        const string source = "using System; using System.Linq.Expressions; class C { string M() => \"abc\".Substring(1); string N() => \"abc\".Substring(4); Expression<Func<string>> E = () => \"abc\".Substring(1); }";
        FormatOptions o = new(); o.Expressions.PreferRangeForLiteralSubstring = true;
        string text = CodeFormatter.Reformat(source, o);
        text.Should().Contain("\"abc\"[1..]");
        text.Should().Contain("\"abc\".Substring(4)");
        text.Should().Contain("() => \"abc\".Substring(1)");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeSemanticStyles_FoldsIfThrowBeforeLiteralReturnButNotComments()
    {
        const string source = "class C { string M(bool b) { if (b) throw new System.Exception(); return \"ok\"; } string N(bool b) { if (b) throw /*keep*/ new System.Exception(); return \"ok\"; } }";
        FormatOptions o = new(); o.Expressions.PreferThrowExpressionForLiteralReturn = true;
        string text = CodeFormatter.Reformat(source, o);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        root.DescendantNodes().OfType<ThrowExpressionSyntax>().Should().ContainSingle();
        root.DescendantNodes().OfType<ThrowStatementSyntax>().Should().ContainSingle();
        text.Should().Contain("/*keep*/");
        CodeFormatter.Reformat(text, o).Should().Be(text);
    }

    [Fact]
    public void ConservativeSemanticStyles_RulesAreOptInAndTomlConfigurable()
    {
        var defaults = ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault());
        defaults.Format.Expressions.PreferRangeForLiteralSubstring.Should().BeFalse();
        var config = ConfigurationToml.Deserialize("[format.expressions]\ndiscard_unused_invocation_results = true\ndiscard_unread_local_assignments = true\nprefer_null_conditional_for_string_length = true\nprefer_index_for_last_string_character = true\nprefer_range_for_literal_substring = true\nprefer_throw_expression_for_literal_return = true");
        config.Format.Expressions.PreferRangeForLiteralSubstring.Should().BeTrue();
        config.Format.Expressions.DiscardUnreadLocalAssignments.Should().BeTrue();
    }
}
