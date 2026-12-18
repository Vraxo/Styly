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
        Assert.Contains("b * c)", result);
        Assert.DoesNotContain("(a)", result);
        Assert.Equal(result, CodeFormatter.Reformat(result, o));
    }

    [Fact]
    public void Parentheses_LeavesCommentsAndAlreadyParenthesizedExpressionsAlone()
    {
        const string source = "class C { int M(int a, int b, int c) => (a /* keep */) + (b * c); }";
        FormatOptions o = new();
        o.Parentheses.AddArithmeticClarity = true;
        o.Parentheses.RemoveSimpleOperandParentheses = true;
        string result = CodeFormatter.Reformat(source, o);
        Assert.Contains("/* keep */", result);
        Assert.Equal(2, CSharpSyntaxTree.ParseText(result).GetRoot().DescendantNodes().OfType<ParenthesizedExpressionSyntax>().Count());
    }

    [Fact]
    public void Parentheses_OptionsDefaultOffAndDeserialize()
    {
        Assert.False(ConfigurationToml.Deserialize(ConfigurationToml.SerializeDefault()).Format.Parentheses.AddArithmeticClarity);
        Assert.True(ConfigurationToml.Deserialize("[format.parentheses]\nadd_arithmetic_clarity = true").Format.Parentheses.AddArithmeticClarity);
    }
}
