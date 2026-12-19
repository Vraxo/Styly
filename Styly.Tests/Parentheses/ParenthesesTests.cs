using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Styly.Cli;
using Styly.Core;

namespace Styly.Tests.Parentheses;

public class ParenthesesTests
{
    [Fact]
    public void Parentheses_AddsSelectedClarityParenthesesAndRemovesSimpleOperands()
    {
        const string source = "class C { bool M(int a, int b, int c) => (a) + b * c > 0 && a < b || b < c; }";
        FormatOptions o = new();
        o.Parentheses.AddArithmeticClarity = true;
        o.Parentheses.AddRelationalClarity = true;
        o.Parentheses.AddOtherBinaryClarity = true;
        o.Parentheses.RemoveSimpleOperandParentheses = true;
        string result = CodeFormatter.Reformat(source, o);
        result.Should().Contain("b * c)");
        result.Should().NotContain("(a)");
        CodeFormatter.Reformat(result, o).Should().Be(result);
    }

    [Fact]
    public void Parentheses_LeavesCommentsAndAlreadyParenthesizedExpressionsAlone()
    {
        const string source = "class C { int M(int a, int b, int c) => (a /* keep */) + (b * c); }";
        FormatOptions o = new();
        o.Parentheses.AddArithmeticClarity = true;
        o.Parentheses.RemoveSimpleOperandParentheses = true;
        string result = CodeFormatter.Reformat(source, o);
        result.Should().Contain("/* keep */");
        CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<ParenthesizedExpressionSyntax>().Count().Should().Be(2);
    }

    [Fact]
    public void Parentheses_OptionsDefaultOffAndDeserialize()
    {
        ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Parentheses.AddArithmeticClarity.Should().BeFalse();
        ConfigurationToml.Deserialize("[format.parentheses]\nadd_arithmetic_clarity = true").Format.Parentheses.AddArithmeticClarity.Should().BeTrue();
    }
}
